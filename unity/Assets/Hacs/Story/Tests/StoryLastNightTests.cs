// The Last Night (stories/lastnight): its files are sound, and its first five minutes go as they are meant to: the flight heard, the watch drawn off and coming back, one before the
// door while the player lies in the room, and whoever only lies still lives. The night's course by the clock is written out for reading.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryLastNightTests
    {
        private static void ThinkAll(World world, double dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, world, dt, new OrderedSet<double> { 0 });

        private static StoryRun Night(string who, uint seed, out StoryStage stage)
        {
            DataFolder content = DataFolder.Content();
            StoryLevel level = StoryLevel.Load(content, "lastnight");
            level.Settings.Player = level.Settings.Players.Find(p => p.Id == who).Preset;
            stage = new StoryStage(StoryFiles.Tables, level, StoryPlace.Load(content, "lastnight"), StoryCast.Player(StoryFiles.Tables, level.Settings), seed);
            return StoryRun.Begin(level, stage, who);
        }

        // (In the town's own numbers, as the files and the plan have them.)
        private static string At(Fighter f) => Plan(f.X[P.Pelvis * 3], f.X[P.Pelvis * 3 + 2]) + "," + f.X[P.Pelvis * 3 + 1].ToString("0.0");

        private static string Plan(double x, double z) { double[] p = StorySpace.Plan(x, z); return p[0].ToString("0.0") + "," + p[1].ToString("0.0"); }

        [Test]
        public void WhoOnlyLiesStillLivesTheFirstFiveMinutes([Values("father", "daughter")] string who, [Values(1u, 2u, 3u)] uint seed)
        {
            StoryRun run = Night(who, seed, out StoryStage stage);
            Think think = run.Stage.Thinker(run, ThinkAll);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            var tale = new List<string>();
            var told = new HashSet<int>();
            int logged = 0, minded = 0;
            double facing = me.Yaw, nearest = 99, chilled = 0, next = 0, lit = 0, reach = 0;
            string by = null, armed = null;
            tale.Add("begins at " + At(me) + (me.Crawling == true ? " lying" : " STANDING") + ", scream of the other " + CryVoice.FlightScreamSeconds(me).ToString("0.00") + " s if it were he");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Hacs.Sim.Engine.Sim.Advance(world, 300, (w, dt) =>
            {
                if (clock.Elapsed.TotalSeconds > 150) Assert.Fail("over 150 s of real time at " + w.Time.ToString("0") + " s of the night");
                // (As the game holds a man whose player touches nothing: he keeps the way he faces, Game/SimStep.cs. Without it he turned after whoever was near, and slid as he turned.)
                me.Move = 0;
                me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(facing) * 3, 0, me.X[P.Pelvis * 3 + 2] - Math.Sin(facing) * 3 };
                think(w, dt);
                if (w.Time > 60 && armed == null) { armed = string.Join("; ", new[] { "a1", "a2", "black1" }.Select(id => { Fighter f = stage.Man(id); return id + " " + (f.Weapon == null ? "no weapon" : f.Weapon.Kind + (f.Weapon.Held ? " held" : " not held")) + (f.OffWeapon == null ? "" : " + " + f.OffWeapon.Kind + (f.OffWeapon.Held ? " held" : " not held")); })); tale.Add("in their hands: " + armed); }
                foreach (StorySound s in stage.Minds.Heard(w, 0.1)) if (told.Add(s.Id) && (s.Kind != "talk" || w.Time > next)) { if (s.Kind == "talk") next = w.Time + 6; tale.Add(w.Time.ToString("0") + " s hears " + s.Kind + " " + s.Near.ToString("0.00") + " at " + Plan(s.X, s.Z)); }
                List<string> log = stage.Minds.Searches[0].Log;
                for (; logged < log.Count; logged++) tale.Add("   " + log[logged]);
                for (; minded < stage.Minds.Log.Count; minded++) if (stage.Minds.Log[minded].Contains(" a1 ") || stage.Minds.Log[minded].Contains(" a2 ") || stage.Minds.Log[minded].Contains("alert") || stage.Minds.Log[minded].Contains("black1")) tale.Add("   . " + stage.Minds.Log[minded]);
                if (w.Time >= chilled) { chilled += 30; tale.Add(w.Time.ToString("0") + " s: air " + (w.Climate?.Air ?? 0).ToString("0") + ", on " + me.Cold?.Ground + ", chill " + (stage.Minds.Breath?.Chill ?? 0).ToString("0.00") + ", breath to " + (stage.Minds.Breath?.Reach ?? 0).ToString("0.0") + " m, at " + At(me) + ", root " + Plan(me.Root[0], me.Root[1]) + " going " + me.RootVelocity[0].ToString("0.000") + "," + me.RootVelocity[1].ToString("0.000") + " yaw " + me.Yaw.ToString("0.00") + " strafe " + me.Strafe + " flat " + Hacs.Sim.Physics.Roots.LowOver(w, me)); }
                lit = Math.Max(lit, stage.Minds.LitAt(w, run.Level, me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2], me.X[P.Pelvis * 3 + 1]));
                reach = Math.Max(reach, stage.Minds.Breath.Reach);
                for (int i = 1; i < w.Fighters.Count; i++)
                {
                    double d = Math.Sqrt(Math.Pow(w.Fighters[i].X[P.Pelvis * 3] - me.X[P.Pelvis * 3], 2) + Math.Pow(w.Fighters[i].X[P.Pelvis * 3 + 2] - me.X[P.Pelvis * 3 + 2], 2));
                    if (d < nearest) { nearest = d; by = stage.Place.Men[i - 1].Id + " at " + w.Time.ToString("0") + " s, " + At(w.Fighters[i]); }
                }
            });
            TestContext.Out.WriteLine("night: " + who + " " + seed + ": " + me.State + " at " + At(me) + ", the nearest came to " + nearest.ToString("0.0") + " m (" + by + "), most light on him " + lit.ToString("0.00") + ", breath heard to " + reach.ToString("0.0")
                + " m, chill " + stage.Minds.Breath.Chill.ToString("0.00") + "\n  " + string.Join("\n  ", tale));
            Assert.That(me.State, Is.EqualTo("up"));
            Assert.That(stage.Minds.Log.Exists(l => l.Contains(">alert")), Is.False, "nobody has seen him");
            Assert.That(nearest, Is.LessThan(4), "one has stood before the door");
            Assert.That(told.Count, Is.GreaterThan(5));
        }
    }
}
