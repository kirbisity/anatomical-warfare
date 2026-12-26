// Whether a man of a story's watch is held up on his round: he means to go on (he is told to walk) and gets nowhere. For any story: the player lies where he begins, nobody is about, the night goes by.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Story.Tests
{
    internal static class HeldUp
    {
        /// <summary>Who walks against something for longer than `least` seconds in the first `seconds` of the night: his id, when, for how long and where. (Half a metre in all that time is not going.)</summary>
        public static List<string> Of(StoryRun run, StoryStage stage, double seconds, double least = 5)
        {
            Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
            World world = stage.World;
            Fighter me = world.Fighters[0];
            double facing = me.Yaw;
            int n = world.Fighters.Count;
            var since = new double[n];
            var at = new double[n][];
            var found = new List<string>();
            void End(int i, double now)
            {
                if (at[i] != null && now - since[i] >= least) found.Add(stage.Place.Men[i - 1].Id + " " + since[i].ToString("0") + "-" + now.ToString("0") + " s at " + string.Join(",", StorySpace.Plan(at[i][0], at[i][1]).Select(v => v.ToString("0.0")))
                    + " to " + (world.Fighters[i].GoTo == null ? "nowhere" : string.Join(",", StorySpace.Plan(world.Fighters[i].GoTo[0], world.Fighters[i].GoTo[2]).Select(v => v.ToString("0.0")))));
                at[i] = null;
            }
            Hacs.Sim.Engine.Sim.Advance(world, seconds, (w, dt) =>
            {
                me.Move = 0;
                me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(facing) * 3, 0, me.X[P.Pelvis * 3 + 2] - Math.Sin(facing) * 3 };
                think(w, dt);
                // (until somebody has found the player: from then on they run and stand after him, and their rounds are over)
                if (stage.Minds.Log.Exists(l => l.Contains(">alert"))) { for (int i = 1; i < n; i++) at[i] = null; return; }
                for (int i = 1; i < n; i++)
                {
                    Fighter f = w.Fighters[i];
                    // (on his round, not after the player he has found: a chase and a fight have their own ways)
                    StoryMind mind = stage.Minds.Minds.Find(m => m.Fighter == i);
                    bool goes = f.State == "up" && f.GoTo != null && f.Move > 0.05 && mind != null && (mind.State == "patrol" || mind.State == "return" || mind.State == "post");
                    double x = f.X[P.Pelvis * 3], z = f.X[P.Pelvis * 3 + 2];
                    if (at[i] != null && goes && (x - at[i][0]) * (x - at[i][0]) + (z - at[i][1]) * (z - at[i][1]) < 0.25) continue;
                    End(i, w.Time);
                    if (goes) { at[i] = new[] { x, z }; since[i] = w.Time; }
                }
            });
            for (int i = 1; i < n; i++) End(i, world.Time);
            return found;
        }
    }
}
