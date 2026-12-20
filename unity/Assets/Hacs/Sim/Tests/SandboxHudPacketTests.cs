using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The HUD packet's fighting ratings (main.js renderHud shows them in the sandbox only): the sandbox's men are named in `r`, any other mode's list is empty.</summary>
    public class SandboxHudPacketTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        private static string LastHud(string entry)
        {
            string last = null;
            var host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Hud) last = Encoding.UTF8.GetString(payload, 0, length);
            }, HrplRebuilt.Version);
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + entry + ",\"seed\":1,\"playAs\":0}");
            host.Receive(LivePackets.Start, start, start.Length);
            double clock = 0;
            for (int i = 0; i < 3; i++)
            {
                var w = new HrplWriter(64);
                w.F64(0.02);
                w.F64(1);
                w.F64(clock += 0.02);
                w.U8(0);
                w.Bytes(Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}"));
                byte[] payload = w.Done();
                host.Receive(LivePackets.Tick, payload, payload.Length);
            }
            return last;
        }

        [Test]
        public void TheSandboxNamesEachMansRating_AndAnotherModeNamesNone()
        {
            string sandbox = LastHud("{\"mode\":\"sandbox\",\"red\":[\"murmillo\",\"secutor\"],\"blue\":[\"retiarius\"],\"place\":\"colosseum\"}");
            Assert.That(sandbox, Is.Not.Null);
            Assert.That(sandbox, Does.Not.Contain("\"r\":[]"), sandbox);
            Assert.That(sandbox, Does.Contain("\"r\":["), sandbox);

            string tutorial = LastHud("{\"mode\":\"tutorial\",\"key\":\"yard\"}");
            Assert.That(tutorial, Is.Not.Null);
            Assert.That(tutorial, Does.Not.Contain("\"r\""), tutorial);
        }
    }
}
