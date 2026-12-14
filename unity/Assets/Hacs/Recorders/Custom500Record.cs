using System.IO;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Player;
using Hacs.Sim.Engine;
using Hacs.Viewer;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Recorders
{
    /// <summary>
    /// Lane 5, round 11: the large battle the player's proof runs (<c>-hacsBattle custom500</c>, BigBattle.CustomFile: England against Japan, 250 a side
    /// in rows on the open field, plus the guards the game adds) recorded through the engine, the same entry and seed the menu's request makes, and stepped
    /// as the live host steps it (SimStep.StepSim, no man played). Fixed: the same steps every time, for FxBench's per-system split at 500 men
    /// (<c>-replay custom500</c>). Explicit: run by name; <c>-steps N</c> (600, ten seconds). Writes Viewer/Showcase/Fx/Replays/Bench~/custom500.bytes
    /// (a folder Unity does not import, so the showcase scene and the player do not carry it).
    /// </summary>
    [Explicit("writes the custom500 replay; run by name")]
    public sealed class Custom500Record
    {
        [Test, Timeout(1800000)]
        public void RecordCustom500()
        {
            int steps = 600;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-steps") steps = int.Parse(args[i + 1]);
            var data = CSharpSim.Data;
            // (GameRequest.Custom(BigBattle.CustomFile(...), seed: 1, playAs: -1)'s entry, as EntryJson writes it)
            GameEntry entry = GameEntry.Parse("{\"mode\":\"custom\",\"battle\":" + BigBattle.CustomFile(BigBattle.CustomCap / 2) + "}");
            ControlPlay play = null;
            SimHost host = null;
            var start = new BattleStart { Key = "custom500", Title = "A custom battle, 500 men and their guards (England against Japan, the proof's custom500)", Made = "entry", Driver = "replay", Judge = null };
            start.Make = () =>
            {
                GameBout made = GameEntries.Create(entry, 1, data.Game, data.Modes.Of(entry.Mode), -1);
                start.Place = made.Place;
                play = data.Play.Fresh();
                host = new SimHost(play, made.World, () => 0, made.Setup.Mode);
                return made.World;
            };
            start.Step = world => SimStep.StepSim(play, world, host.Command, host.Orders.Orders, null, host.Hooks);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            byte[] file = BattleRecorder.RecordBytes(data.T, data.Faces, start, new BattleRun { Steps = steps, Version = HrplRebuilt.Version }, out BattleResult result);
            Assert.IsNull(result.Stop, "stopped: " + result.Stop);
            string dir = Path.Combine(Application.dataPath, "Hacs", "Viewer", "Showcase", "Fx", "Replays", "Bench~");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "custom500.bytes"), file);
            IFrameSource source = RecordedJsFrames.FromBytes(file);
            Debug.Log("[fx] custom500 recorded: " + file.Length + " bytes, " + source.FrameCount + " frames, " + source.FighterCount + " men, " + source.Events.Count + " events, in " + clock.Elapsed.TotalSeconds.ToString("F0") + " s");
            Assert.GreaterOrEqual(source.FighterCount, 500);
        }
    }
}
