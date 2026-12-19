#if !UNITY_5_3_OR_NEWER // dotnet-sim only: it links the viewer's LiveKeys (Hacs.Sim.Tests.csproj), which Unity's Hacs.Sim.Tests assembly does not see
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Host;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>Lane hud-rest: the Conclude button's tick JSON, and the C# host's HUD packet (nausea, chill, generals, a defeat awaiting Conclude).</summary>
    public class HudRestTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        [Test]
        public void ConcludeGoesOutOnceAsAnAction()
        {
            var keys = new LiveKeys();
            Assert.That(keys.Json(), Is.Null);
            keys.Conclude();
            Assert.That(keys.Json(), Is.EqualTo("{\"actions\":[{\"kind\":\"conclude\"}]}"));
            keys.Sent();
            Assert.That(keys.Json(), Is.Null, "spent with the tick that carried it");
        }

        [Test]
        public void ADuelsTickSendsTheHudPacketWithNobodyOnTheirKnees()
        {
            string hud = null;
            var live = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Hud) hud = Encoding.UTF8.GetString(payload, 0, length);
                if (kind == LivePackets.Error) throw new InvalidOperationException(Encoding.UTF8.GetString(payload, 0, length));
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"versus\",\"red\":[\"boxer\"],\"blue\":[\"unskilled\"],\"place\":\"colosseum\"},\"seed\":3,\"playAs\":0}");
            live.Receive(LivePackets.Start, start, start.Length);
            byte[] json = Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}");
            var tick = new byte[25 + json.Length];
            json.CopyTo(tick, 25);
            BitConverter.GetBytes(0.05).CopyTo(tick, 0);
            BitConverter.GetBytes(1.0).CopyTo(tick, 8);
            live.Receive(LivePackets.Tick, tick, tick.Length);
            Assert.That(hud, Is.EqualTo("{\"s\":[],\"g\":[],\"p\":0}"), "a clean duel: no one sick or cold, no general, no defeat called");
        }
    }
}
#endif
