using System.IO;
using Hacs.Game.Frames;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Viewer;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Recorders
{
    /// <summary>
    /// (Under Recorders, its own editor-only assembly, not the presentation: a recorder fights the battle through the engine and its test helpers.)
    /// Lane 5, round 2: sarhu60 recorded again by the C# from the JS's createWorld call, in the newest wire version (v14: the shots and their
    /// landings in EVENTS), so the gun smoke and the ground kicks are the real volleys'. Explicit: run by name with <c>-world0 DIR</c> (jsbattle.mjs
    /// --fight sarhu60 --steps 1200 --no-judge writes DIR/world0); writes Viewer/Showcase/Fx/Replays/sarhu60-shots.bytes (the Showcase lists it).
    /// </summary>
    [Explicit("writes the sarhu60 replay; run by name")]
    public sealed class Sarhu60Record
    {
        [Test]
        public void RecordSarhu60()
        {
            string world0 = null;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-world0") world0 = args[i + 1];
            if (world0 == null) Assert.Ignore("-world0 DIR (jsbattle.mjs --fight sarhu60 --steps 1200 --no-judge writes it): not given, nothing recorded");
            var data = CSharpSim.Data;
            OrderedSet<double> still = null;
            var start = new BattleStart
            {
                Key = "sarhu60-shots", Title = "The battle of Sarhu, sixty men (the C# record, v14: its shots)", Place = null, Made = "args", Driver = "replay",
                Make = () =>
                {
                    World world = Hacs.Sim.Tests.Orc.OrcFights.Made(data.T, data.Ai, "sarhu60", world0, out _);
                    if (world.Perceiver == null)
                    {
                        Fighter lastRed = null;
                        foreach (Fighter f in world.Fighters) if (f.Corner == "red") lastRed = f;
                        world.Perceiver = lastRed?.Id;
                    }
                    still = Hacs.Sim.Tests.Orc.OrcFights.Still("sarhu60", world);
                    return world;
                },
                Step = world =>
                {
                    Hacs.Sim.AI.Think.ThinkAll(data.Ai, world, 1.0 / 60, still);
                    Stepping.Step(world, 1.0 / 60);
                },
                Judge = null,
            };
            byte[] file = BattleRecorder.RecordBytes(data.T, data.Faces, start, new BattleRun { Steps = 1200, Version = HrplRebuilt.Version }, out BattleResult result);
            Assert.IsNull(result.Stop, "stopped: " + result.Stop);
            // (beside the pilot, not over it: Viewer/Replays/sarhu60.bytes is the JS's v12 record the hub's goldens pin; needs/mac-fx.md FX7)
            string path = Path.Combine(Application.dataPath, "Hacs", "Viewer", "Showcase", "Fx", "Replays", "sarhu60-shots.bytes");
            File.WriteAllBytes(path, file);
            IFrameSource source = RecordedJsFrames.FromBytes(file);
            var shots = new System.Collections.Generic.List<FightShot>();
            int fired = 0, landed = 0;
            for (int f = 0; f < source.FrameCount; f++) { shots.Clear(); source.ShotsAt(f, shots); fired += shots.Count; shots.Clear(); source.LandingsAt(f, shots); landed += shots.Count; }
            Debug.Log("[fx] sarhu60 recorded: " + file.Length + " bytes, " + source.FrameCount + " frames, " + source.Events.Count + " events, shots " + fired + ", landings " + landed);
            Assert.Greater(fired, 0, "the volleys are in");
        }
    }
}
