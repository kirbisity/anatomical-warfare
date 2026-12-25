using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Kits.Tests
{
    /// <summary>
    /// The drawn sole against the floor over fights the sim itself runs (dotnet only: it reads the sim's files from the repository): Ming elites before Pyongyang's walls, on ground that
    /// rises and falls. A foot bears where the sim has it planted: no step under way, not lifted.
    /// </summary>
    public class FootOnTheGroundTests
    {
        private static string Repo()
        {
            string at = AppContext.BaseDirectory;
            while (at != null && !Directory.Exists(Path.Combine(at, "unity", "Assets", "Hacs", "Sim", "Data"))) at = Path.GetDirectoryName(at);
            Assert.That(at, Is.Not.Null, "the repository over " + AppContext.BaseDirectory);
            return at;
        }

        private static BodyRecord Record(BodyModel body)
        {
            Lengths l = body.Lengths;
            var record = new BodyRecord { HeightM = (double)body.HeightM };
            record.Lengths[BodyRecord.Ankle] = l.Ankle; record.Lengths[BodyRecord.Shank] = l.Shank; record.Lengths[BodyRecord.Thigh] = l.Thigh; record.Lengths[BodyRecord.Trunk] = l.Trunk;
            record.Lengths[BodyRecord.NeckToHead] = l.NeckToHead; record.Lengths[BodyRecord.HipSpan] = l.HipSpan; record.Lengths[BodyRecord.ShoulderSpan] = l.ShoulderSpan;
            record.Lengths[BodyRecord.UpperArm] = l.UpperArm; record.Lengths[BodyRecord.ForearmToFist] = l.ForearmToFist; record.Lengths[BodyRecord.HeadRadius] = l.HeadRadius;
            return record;
        }

        /// <summary>The order the men have, and how fast they go under it (m/s).</summary>
        [TestCase("hold", 0, 0.3)]
        [TestCase("advance", 0.5, 1.1)]
        [TestCase("charge", 1.8, 9)]
        public void ABearingFootsSoleIsOnTheFloor(string order, double slowest, double fastest)
        {
            string repo = Repo(), hacs = Path.Combine(repo, "unity", "Assets", "Hacs");
            var data = new LiveHostData(n => File.ReadAllText(Path.Combine(hacs, "Sim", "Data", n)), p => File.ReadAllText(Path.Combine(repo, "assets", p)));
            const string man = "{\"unit\":\"ming.elite.guandao\",\"at\":[";
            string men = string.Join(",", Enumerable.Range(0, 6).Select(i => man + (-52 - 2 * (i / 2)) + "," + (i % 2 == 0 ? "-1.5" : "1.5") + "]}"));
            string battle = "{\"version\":1,\"map\":\"pyongyang\",\"weather\":\"snow\",\"factions\":{\"red\":\"ming\",\"blue\":\"ming\"},\"allies\":{\"red\":[],\"blue\":[]},\"sides\":{\"red\":{\"men\":["
                + man + "-60,6],\"leads\":true}," + men + "],\"formation\":\"hand\"},\"blue\":{\"men\":[" + man + "-7,0],\"leads\":true}],\"formation\":\"hand\"}},\"lead\":{\"corner\":\"red\",\"index\":0},\"rolls\":0,\"tier\":0.5,\"budgetScale\":1}";
            var made = GameEntries.Create(GameEntry.Parse("{\"mode\":\"custom\",\"still\":\"blue\",\"battle\":" + battle + "}"), 1, data.Game, data.Modes.Of("custom"), 0);
            World world = made.World;
            int player = made.PlayerOf(0);
            var host = new SimHost(data.Play.Fresh(), world, () => 0, made.Setup.Mode, Data.ParseJson("{\"player\":" + player + ",\"standStill\":\"blue\"}", "test"), null, 600);
            Func<double, double, double, double> floor = PlaceFxReader.FloorOf(world);
            var rigs = world.Fighters.Select(f => new Rig(Record(f.Body))).ToList();
            var frames = new BoneFrame[Rig.BoneCount];
            var points = new D3[P.Count];
            var off = new List<double>();
            var pitch = new List<double>();
            double sunk = 0, speed = 0;
            int paces = 0, told = 0;
            for (int t = 0; t < 60 * 9; t++)
            {
                var actions = new List<DataNode>();
                if (t == 30) actions.Add(Data.ParseJson("{\"kind\":\"order\",\"fighter\":" + player + ",\"order\":\"" + order + "\"}", "test"));
                host.Tick(new HostTick { Dt = 1 / 60.0, Speed = 1, RealNow = t / 60.0, Actions = actions, View = new PadView { Eye = new double[] { -3, 0 }, At = new double[] { -7, 0 }, Half = 0.6 } });
                if (t < 60 * 3) continue;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter f = world.Fighters[i];
                    if (f.Corner != "red" || i == player || f.State != "up" || f.Body.Inputs.Name == "General's Retainer") continue;
                    speed += Math.Sqrt(f.RootVelocity[0] * f.RootVelocity[0] + f.RootVelocity[1] * f.RootVelocity[1]);
                    paces++;
                    for (int p = 0; p < P.Count; p++) points[p] = new D3(f.X[p * 3], f.X[p * 3 + 1], f.X[p * 3 + 2]);
                    rigs[i].BoneFrames(points, frames, floor);
                    for (int s = 0; s < 2; s++)
                    {
                        Foot foot = s == 0 ? f.Feet.L : f.Feet.R;
                        BoneFrame drawn = frames[s == 0 ? Rig.LFoot : Rig.RFoot];
                        double low = FootRoll.Lowest(drawn, f.Body.Lengths.Ankle, (double)f.Body.HeightM, floor);
                        sunk = Math.Max(sunk, -low);
                        if (foot.Step != null || foot.Lifted == true) continue;
                        off.Add(Math.Abs(low));
                        if (Math.Abs(low) > 0.005 && told++ < 12) TestContext.Out.WriteLine("  t " + (t / 60.0).ToString("F2") + " man " + i + (s == 0 ? " L" : " R") + " low " + Mm(low) + " ankle over " + Mm(points[s == 0 ? P.LFoot : P.RFoot].Y - floor(drawn.Origin.X, drawn.Origin.Z, drawn.Origin.Y) - f.Body.Lengths.Ankle) + " pitch " + (Math.Asin(drawn.Y.Y) * 57.3).ToString("F0") + " pose " + (f.RunPose ?? 0).ToString("F2"));
                        pitch.Add(Math.Asin(drawn.Y.Y) * 180 / Math.PI);
                    }
                }
            }
            Assert.That(paces, Is.GreaterThan(500), "men seen");
            speed /= paces;
            off.Sort(); pitch.Sort();
            string seen = order + ": " + speed.ToString("F2") + " m/s, " + off.Count + " feet bearing: off the floor half " + Mm(off[off.Count / 2]) + ", 95% " + Mm(off[(int)(off.Count * 0.95)]) + ", 99% " + Mm(off[(int)(off.Count * 0.99)]) + ", most " + Mm(off[off.Count - 1])
                + "; in the floor at most " + Mm(sunk) + "; pitched " + pitch[0].ToString("F0") + " to " + pitch[pitch.Count - 1].ToString("F0") + " deg";
            TestContext.Out.WriteLine(seen);
            Assert.That(speed, Is.InRange(slowest, fastest), seen);
            Assert.That(off[(int)(off.Count * 0.99)], Is.LessThan(0.005), seen);
            Assert.That(sunk, Is.LessThan(0.01), seen);
        }

        private static string Mm(double m) => (m * 1000).ToString("F1") + " mm";
    }
}
