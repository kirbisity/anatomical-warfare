using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane smooth-near: a big battle's poses drawn between their beats in the frames the live host writes (LiveProxyBlend, main.js smoothProxies).
    /// A 60-man custom battle, played, stepped a second: each pose blended lies between the pose he left and the one he was given, and the
    /// world is put back exactly (its hash as before) every step.
    /// </summary>
    public class LiveProxyBlendTests
    {
        [Test]
        public void PosesAreDrawnBetweenTheirBeatsAndTheWorldIsPutBack()
        {
            var run = new BigBattleBench.Run();
            run.Host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { });
            byte[] start = System.Text.Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(30) + "},\"seed\":1,\"playAs\":0}");
            run.Host.Receive(LivePackets.Start, start, start.Length);
            World world = run.Host.World;
            SimHost host = run.Host.Host;
            LiveHostData data = BigBattleBench.HostData.Value;
            BigBattleBench.Tick(run, 0, BigBattleBench.CameraView);   // (as the live host: the man played's command made by the pad before the steps read it)
            var blend = new LiveProxyBlend();
            int blended = 0, pelvis = P.Pelvis * 3;
            for (int s = 0; s < 60; s++)
            {
                SimStep.ThinkStep(data.Play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                Stepping.Step(world, SimStep.Step, null);
                string before = WorldHash.Of(world);
                var was = new double[world.Fighters.Count][];
                for (int i = 0; i < was.Length; i++) was[i] = (double[])world.Fighters[i].X.Clone();
                int count = blend.Apply(world, 0);
                blended += count;
                for (int i = 0; i < was.Length; i++)
                {
                    Fighter f = world.Fighters[i];
                    if (f.ProxyFromF32 == null) continue;
                    double from = f.ProxyFromF32[pelvis], to = was[i][pelvis], drawn = f.X[pelvis];
                    double lo = from < to ? from : to, hi = from < to ? to : from;
                    Assert.That(drawn, Is.InRange(lo - 1e-6, hi + 1e-6), "man " + i + "'s pelvis drawn between the pose he left and his own");
                }
                blend.Restore();
                for (int i = 0; i < was.Length; i++) Assert.That(world.Fighters[i].X, Is.EqualTo(was[i]), "man " + i + " put back");
                Assert.That(WorldHash.Of(world), Is.EqualTo(before), "the world as it was, step " + s);
            }
            Assert.That(blended, Is.GreaterThan(0), "some poses were drawn between their beats");
        }
    }
}
