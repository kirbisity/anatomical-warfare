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

        // (Who stands nearest to a man, and how near.)
        private static string Near(World w, int id)
        {
            int who = -1;
            double least = 99;
            for (int i = 0; i < w.Fighters.Count; i++)
            {
                if (i == id) continue;
                double d = Math.Sqrt(Math.Pow(w.Fighters[i].X[P.Pelvis * 3] - w.Fighters[id].X[P.Pelvis * 3], 2) + Math.Pow(w.Fighters[i].X[P.Pelvis * 3 + 2] - w.Fighters[id].X[P.Pelvis * 3 + 2], 2));
                if (d < least) { least = d; who = i; }
            }
            return who + " (" + least.ToString("0.0") + " m), going " + Math.Sqrt(Math.Pow(w.Fighters[id].RootVelocity[0], 2) + Math.Pow(w.Fighters[id].RootVelocity[1], 2)).ToString("0.0") + " m/s";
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
            var hears = new NightTale(stage, run.Level, tale);
            int minded = 0;
            double facing = me.Yaw, nearest = 99, chilled = 0, lit = 0, reach = 0;
            string by = null, armed = null;
            tale.Add("begins at " + At(me) + (me.Crawling == true ? " lying" : " STANDING") + ", scream of the other " + CryVoice.FlightScreamSeconds(me).ToString("0.00") + " s if it were he");
            Hacs.Sim.Engine.Sim.Advance(world, 300, (w, dt) =>
            {
                // (As the game holds a man whose player touches nothing: he keeps the way he faces, Game/SimStep.cs. Without it he turned after whoever was near, and slid as he turned.)
                me.Move = 0;
                me.GoTo = new[] { me.X[P.Pelvis * 3] + Math.Cos(facing) * 3, 0, me.X[P.Pelvis * 3 + 2] - Math.Sin(facing) * 3 };
                think(w, dt);
                if (w.Time > 60 && armed == null) { armed = string.Join("; ", new[] { "a1", "a2", "black1" }.Select(id => { Fighter f = stage.Man(id); return id + " " + (f.Weapon == null ? "no weapon" : f.Weapon.Kind + (f.Weapon.Held ? " held" : " not held")) + (f.OffWeapon == null ? "" : " + " + f.OffWeapon.Kind + (f.OffWeapon.Held ? " held" : " not held")); })); tale.Add("in their hands: " + armed); }
                hears.Look(w);
                for (; minded < stage.Minds.Log.Count; minded++) if (stage.Minds.Log[minded].Contains(" a1 ") || stage.Minds.Log[minded].Contains(" a2 ") || stage.Minds.Log[minded].Contains("alert") || stage.Minds.Log[minded].Contains("black1")) tale.Add("   . " + stage.Minds.Log[minded]);
                if (w.Time >= chilled) { chilled += 30; tale.Add(w.Time.ToString("0") + " s: air " + (w.Climate?.Air ?? 0).ToString("0") + ", on " + me.Cold?.Ground + ", chill " + (stage.Minds.Breath?.Chill ?? 0).ToString("0.00") + ", breath to " + (stage.Minds.Breath?.Reach ?? 0).ToString("0.0") + " m, at " + At(me) + ", root " + Plan(me.Root[0], me.Root[1]) + " going " + me.RootVelocity[0].ToString("0.000") + "," + me.RootVelocity[1].ToString("0.000") + " yaw " + me.Yaw.ToString("0.00") + " strafe " + me.Strafe + " flat " + Hacs.Sim.Physics.Roots.LowOver(w, me)); }
                lit = Math.Max(lit, stage.Minds.LitOn(w, run.Level, me));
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
            Assert.That(hears.Told, Is.GreaterThan(5));
        }

        // The second black samurai goes through the house of the jar terrace: under the lintels bent, his horns scraping on them, over whoever lies flat beneath its hall.
        [Test]
        public void TheBlackOneGoesBentThroughTheHouseOverWhoLiesUnderItsHall([Values("father", "daughter")] string who)
        {
            DataFolder content = DataFolder.Content();
            StoryLevel level = StoryLevel.Load(content, "lastnight");
            level.Settings.Player = level.Settings.Players.Find(p => p.Id == who).Preset;
            StoryPlace place = StoryPlace.Load(content, "lastnight");
            place.Men.RemoveAll(m => m.Id != "black2");
            place.Searches.RemoveAll(s => s.Id != "black2");
            place.Opening = null;
            var stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
            StoryRun run = StoryRun.Begin(level, stage, who);
            World world = stage.World;
            Fighter me = world.Fighters[0], he = stage.Man("black2");
            double[] mouth = StorySpace.Ground(21.3, 79.3), under = StorySpace.Ground(21.3, 76.9);
            Fighters.PlaceOnFloor(me, mouth[0], mouth[1], 0, Math.Atan2(-(under[1] - mouth[1]), under[0] - mouth[0]));
            me.CrawlChosen = true;
            IntentFns.StartCrawl(world, me, "goes down", keep: true);
            double facing = me.Yaw, nearest = 99, bent = 0, bowed = -9, entered = double.NaN, off = double.NaN, stuck = 0;
            int logged = 0;
            var tale = new List<string>();
            var told = new HashSet<int>();
            var all = new HashSet<int>();
            double wrong = 0, low = 99;
            int creaks = 0, steps = 0, breaths = 0;
            string loud = "";
            Think think = stage.Thinker(run, ThinkAll);
            Hacs.Sim.Engine.Sim.Advance(world, 330, (w, dt) =>
            {
                bool goes = StoryMinds.Flat(me, under) > 0.5 && w.Time < 60;
                me.Move = goes ? 1 : 0;
                me.GoTo = goes ? new[] { under[0], 0, under[1] } : new[] { me.X[P.Pelvis * 3] + Math.Cos(facing) * 3, 0, me.X[P.Pelvis * 3 + 2] - Math.Sin(facing) * 3 };
                think(w, dt);
                bool inside = stage.Minds.Searches[0].House == "l1a" && he.X[P.Pelvis * 3 + 1] > 1.4;
                bool stands = inside && stage.Minds.Searches[0].Listening;
                double ear = me.X[P.Head * 3 + 1];
                double Off(double x, double z, int part) => Math.Sqrt(Math.Pow(x - he.X[part * 3], 2) + Math.Pow(z - he.X[part * 3 + 2], 2));
                foreach (StorySound s in stage.Minds.Heard(w, 0.1))
                {
                    if (s.Fighter != he.Id || !all.Add(s.Id)) continue;
                    // (Whoever lies there knows by his ear where above him the man is: each sound comes from where he is, and from over the boards.)
                    wrong = Math.Max(wrong, Off(s.X, s.Z, s.Kind == "horns" ? P.Head : P.Pelvis));
                    if (inside) low = Math.Min(low, s.Y - ear);
                    if (stands && s.Kind != "creak") loud += s.Kind + " ";
                    if (s.Kind == "creak") { creaks++; tale.Add(w.Time.ToString("0.0") + " s a board gives at " + Plan(s.X, s.Z) + ", " + s.Y.ToString("0.00")); }
                }
                if (inside)
                {
                    foreach (StoryStep step in stage.Minds.Steps(w)) { steps++; wrong = Math.Max(wrong, Off(step.X, step.Z, P.Pelvis)); low = Math.Min(low, step.Y - ear); }
                    foreach (double[] at in stage.Minds.AtWork(w)) { breaths++; wrong = Math.Max(wrong, Off(at[0], at[2], P.Head)); low = Math.Min(low, at[1] - ear); }
                }
                foreach (StorySound s in stage.Minds.Sounds.Last)
                    if (s.Kind == "horns" && told.Add(s.Id)) tale.Add(w.Time.ToString("0.0") + " s horns at " + Plan(s.X, s.Z) + ", " + s.Y.ToString("0.00"));
                foreach (string line in stage.Minds.Searches[0].Log.Skip(logged)) { tale.Add("   " + line + ", he at " + At(he)); if (line.Contains("stuck")) stuck++; }
                logged = stage.Minds.Searches[0].Log.Count;
                bent = Math.Max(bent, he.Stoops);
                {
                    int head = P.Head * 3;
                    double over = Terrain.UndersideAt(w.Arena.Terrain, he.X[head], he.X[head + 2], he.Lift ?? 0, 1.2, 0.45), top = he.X[head + 1] + he.Radius[P.Head];
                    if (over < 4 && w.Time - bowed > 0.5 && he.Lift > 0.5 && over - (he.Lift ?? 0) < 2.1) { bowed = w.Time; tale.Add(w.Time.ToString("0.00") + " s under " + (over - he.Lift.Value).ToString("0.00") + ": his head " + (top - he.Lift.Value).ToString("0.00") + ", helmet " + he.HelmetHigh.ToString("0.00")
                        + ", crest " + he.CrestHigh.ToString("0.00") + ", low over " + he.LowOver.ToString("0.00") + ", going " + Math.Sqrt(he.RootVelocity[0] * he.RootVelocity[0] + he.RootVelocity[1] * he.RootVelocity[1]).ToString("0.0")); }
                }
                if (inside && double.IsNaN(entered)) entered = w.Time;
                if (!inside && !double.IsNaN(entered) && double.IsNaN(off)) off = w.Time;
                if (inside) nearest = Math.Min(nearest, StoryMinds.Flat(he, new[] { me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2] }));
            });
            TestContext.Out.WriteLine("night: the black one and " + who + ": in the house from " + entered.ToString("0") + " to " + off.ToString("0") + " s, bent " + bent.ToString("0.00") + ", " + told.Count + " scrapes, " + creaks + " boards, steps heard in " + steps + " looks, breath in " + breaths + "; the furthest a sound was from him " + wrong.ToString("0.00") + " m, the lowest over the ear " + low.ToString("0.00") + " m, while he stood also: " + (loud == "" ? "nothing" : loud) + "; over him to " + nearest.ToString("0.0")
                + " m; " + who + " " + me.State + (me.Crawling == true ? " lying" : " NOT LYING") + " at " + At(me) + "; he " + he.State + "\n  " + string.Join("\n  ", tale));
            Assert.That(stuck, Is.Zero, "his way is sound");
            Assert.That(entered, Is.GreaterThan(60).And.LessThan(300), "he comes by and by");
            Assert.That(off, Is.GreaterThan(entered + 15), "and goes again");
            Assert.That(bent, Is.GreaterThan(0.2));
            Assert.That(told.Count, Is.GreaterThanOrEqualTo(2), "a lintel into the room, another into the hall");
            Assert.That(nearest, Is.LessThan(2), "he stands over him");
            Assert.That(steps, Is.GreaterThan(0), "his steps are heard from below");
            Assert.That(breaths, Is.GreaterThan(0), "and his breath");
            Assert.That(creaks, Is.GreaterThanOrEqualTo(1), "and the boards while he stands");
            Assert.That(loud, Is.Empty, "and nothing else while he stands");
            Assert.That(wrong, Is.LessThan(0.8), "each from where he is");
            Assert.That(low, Is.GreaterThan(0.2), "and from above");
            Assert.That(me.State, Is.EqualTo("up"));
            Assert.That(stage.Minds.Log.Exists(l => l.Contains(">alert")), Is.False, "who lies still under the boards is not found");
        }

        [Test]
        public void NoLightComesThroughAWallAndALowOneLeavesHisHeadInIt()
        {
            StoryRun run = Night("father", 1, out StoryStage stage);
            foreach (StoryMind mind in stage.Minds.Minds) mind.Lantern = null;
            stage.Place.Lights.Clear();
            double Lit(double lx, double lz, double ly, double x, double z, double y, double tall = 0)
            {
                stage.Place.Lights.Clear();
                stage.Place.Lights.Add(new StoryLight { At = StorySpace.Ground(lx, lz), Reach = 10, Lit = 1, Y = 0, High = ly, Show = "lantern" });
                double[] at = StorySpace.Ground(x, z);
                return stage.Minds.LitAt(stage.World, run.Level, at[0], at[1], y, tall);
            }
            // The lane, and in it past nothing; from the family's yard through its east wall, and through the breach in that wall (z 27.9).
            double open = Lit(33, 12, 1, 33, 16, 0.6), wall = Lit(29, 20, 1, 33, 20, 0.6), breach = Lit(29.5, 27.9, 1, 33, 27.9, 0.6);
            TestContext.Out.WriteLine("light: open " + open.ToString("0.00") + ", through the yard's wall " + wall.ToString("0.00") + ", through the breach " + breach.ToString("0.00"));
            Assert.That(open, Is.EqualTo(0.6).Within(0.02));
            Assert.That(wall, Is.Zero, "a wall stops it");
            Assert.That(breach, Is.EqualTo(0.65).Within(0.02), "a gap lets it by");
            // A wall 1.1 m high put across the lane between: his knees are dark, his chest and his head are not.
            StoryPlace place = StoryPlace.Load(DataFolder.Content(), "lastnight");
            place.Ground.Add(new SectionTerrain { Kind = "wall", At = StorySpace.Ground(33, 14), Size = new double[] { 6, 0.3 }, Bottom = -0.5, Top = 1.1 });
            StoryLevel level = StoryLevel.Load(DataFolder.Content(), "lastnight");
            stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
            run = StoryRun.Begin(level, stage, "father");
            foreach (StoryMind mind in stage.Minds.Minds) mind.Lantern = null;
            double low = Lit(33, 12, 1, 33, 16, 0.5), whole = Lit(33, 12, 1, 33, 16, 0.5, 1.1);
            TestContext.Out.WriteLine("light: over a low wall his knees " + low.ToString("0.00") + ", all of him " + whole.ToString("0.00"));
            Assert.That(low, Is.Zero);
            Assert.That(whole, Is.InRange(0.15, 0.45), "a part of him");
        }

        [Test]
        public void NobodyLosesHisWeaponOrStaggersInTheFirstMinuteAndAHalf([Values(1u, 2u)] uint seed)
        {
            StoryRun run = Night("father", seed, out StoryStage stage);
            Think think = run.Stage.Thinker(run, ThinkAll);
            World world = stage.World;
            var tale = new List<string>();
            var held = new HashSet<string>();
            for (int i = 1; i < world.Fighters.Count; i++) if (world.Fighters[i].Weapon != null && world.Fighters[i].Weapon.Held) held.Add(stage.Place.Men[i - 1].Id);
            int read = 0;
            Hacs.Sim.Engine.Sim.Advance(world, 95, (w, dt) =>
            {
                think(w, dt);
                if (read > w.Events.Count) read = 0;
                for (; read < w.Events.Count; read++)
                {
                    SimEvent e = w.Events[read];
                    if (e.Kind != "disarmed" && e.Kind != "dropped" && e.Kind != "fall" && e.Kind != "knockdown" && e.Kind != "staggered" && e.Kind != "impact" && e.Kind != "trodden") continue;
                    int id = (int)(e.Fighter ?? e.Defender ?? -1);
                    tale.Add(e.Time.ToString("0.00") + " " + e.Kind + " " + (id > 0 ? stage.Place.Men[id - 1].Id + " at " + At(w.Fighters[id]) : "?") + " " + e.Weapon + " " + (e.Effects == null ? "" : string.Join(", ", e.Effects)) + (id > 0 ? " " + stage.Minds.Minds[id - 1].State + " near " + Near(w, id) : ""));
                }
            });
            for (int i = 1; i < world.Fighters.Count; i++)
                if (held.Contains(stage.Place.Men[i - 1].Id) && (world.Fighters[i].Weapon == null || !world.Fighters[i].Weapon.Held)) tale.Add("empty-handed after 95 s: " + stage.Place.Men[i - 1].Id + " at " + At(world.Fighters[i]));
            TestContext.Out.WriteLine("arms: " + held.Count + " armed men; " + (tale.Count == 0 ? "all keep them" : string.Join(" | ", tale)));
            Assert.That(tale, Is.Empty);
        }

        // Upright in the corner beside the door, hidden by the wall, and pushing against it at a run while the listener stands outside: he hears it.
        [Test]
        public void WhoPushesAgainstTheWallBesideTheListenerIsHeard([Values(false, true)] bool pushes)
        {
            StoryRun run = Night("daughter", 1, out StoryStage stage);
            Think think = run.Stage.Thinker(run, ThinkAll);
            World world = stage.World;
            Fighter me = world.Fighters[0];
            double[] corner = StorySpace.Ground(20.55, 27.2), wall = StorySpace.Ground(20.3, 24.5);
            Fighters.PlaceOnFloor(me, corner[0], corner[1], 0.85, Math.PI / 2);
            me.CrawlChosen = false;
            if (me.Crawling == true) Hacs.Game.Control.ControlFns.PlayerCrawl(world, me, false);
            string heard = null;
            Hacs.Sim.Engine.Sim.Advance(world, 105, (w, dt) =>
            {
                bool now = pushes && w.Time > 60;
                me.Move = now ? 1 : 0;
                me.RunMode = now;
                me.GoTo = new[] { wall[0], 0, wall[1] };
                think(w, dt);
                if (heard == null) heard = stage.Minds.Log.Find(l => l.Contains("heard him") || l.Contains("saw him"));
            });
            TestContext.Out.WriteLine("night: in the corner by the door, " + (pushes ? "pushing at the wall" : "standing still") + ": " + (heard ?? "nobody marks her") + "; she is " + me.State + " at " + At(me));
            if (pushes) Assert.That(heard, Is.Not.Null); else Assert.That(heard, Is.Null);
        }

        // How far a man is heard goes by what he wears: the black samurai's plates are heard from far before he sees anybody, a man in his shirt hardly.
        [Test]
        public void MoreIronIsHeardFromFurther()
        {
            StoryRun run = Night("father", 1, out StoryStage stage);
            double Heard(string id, double speed)
            {
                Fighter man = id == null ? stage.World.Fighters[0] : stage.Man(id);
                return stage.Minds.Step(speed, speed >= stage.Minds.Config.RunSpeed, stage.Minds.Harness(man), man, id != null);
            }
            TestContext.Out.WriteLine("heard: at 0.9 m/s black2 (" + StoryMinds.Kit(stage.Man("black2")).ToString("0.0") + " kg) " + Heard("black2", 0.9).ToString("0.0") + " m, a1 (" + StoryMinds.Kit(stage.Man("a1")).ToString("0.0") + " kg) "
                + Heard("a1", 0.9).ToString("0.0") + " m, the father (" + StoryMinds.Kit(stage.World.Fighters[0]).ToString("0.0") + " kg) " + Heard(null, 0.9).ToString("0.0") + " m; running " + Heard("black2", 3).ToString("0.0") + ", " + Heard("a1", 3).ToString("0.0")
                + ", " + Heard(null, 3).ToString("0.0"));
            Assert.That(Heard("black2", 0.9), Is.GreaterThan(18));
            Assert.That(Heard("black2", 0.9), Is.GreaterThan(Heard("a1", 0.9) + 3));
            Assert.That(Heard(null, 0.9), Is.LessThan(5));
        }
    }
}
