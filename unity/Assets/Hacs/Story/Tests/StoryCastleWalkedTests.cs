// Dunnottar's written ways played by a body from the Black Hill to an ending: every room, door, stair, drop, water and rest of them in the one world, with the watch standing at its posts.
// The legs between two areas are the places' own proven walks; the ground between one leg and the next is found on the solids, as a player finds it.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryCastleWalkedTests
    {
        private static StoryLevel Level => StorySeaTests.LevelOnce.Value;
        private static CfgWorldTerrain Spec => StoryFiles.Tables.Config.World.Terrain;

        // Each link's walk from its first area to its second, a hand's length apart ([x, floor, z]), on the ground with its doors open.
        private static readonly Lazy<Dictionary<string, List<double[]>>> Legs = new Lazy<Dictionary<string, List<double[]>>>(() =>
        {
            StoryPlace place = StorySeaTests.PlaceOnce.Value;
            Def def = place.ToDef();
            var states = new OrderedMap<string, string>();
            foreach (StoryDoor door in place.Doors) states[door.Gate] = "open";
            TerrainData ground = StageFns.StageTerrain(StoryFiles.Tables.Config, def, new List<string> { def.Sections[0].Id }, states);
            var legs = new Dictionary<string, List<double[]>>();
            foreach (string part in new[] { "place.json", "place-top.json", "place-sea.json", "place-palace.json", "place-deep.json" })
            {
                DataNode proof = StoryFiles.Content.Parse("stories/dunnottar/" + part)["proof"];
                foreach (string list in new[] { "walks", "drops" })
                    if (proof.Has(list))
                        foreach (DataNode walk in proof[list].Items)
                        {
                            List<double[]> points = StorySeaTests.Points(walk["points"]);
                            double floor = Terrain.FloorAt(ground, points[0][0], points[0][1], walk.Has("floor") ? walk["floor"].Number() + 0.5 : double.PositiveInfinity);
                            string key = walk["link"].Text();
                            if (list == "walks")
                            {
                                List<double[]> leg = StorySeaTests.Walk(ground, points, floor, out string why);
                                // (written from its far end; or in two parts, one in each room's file)
                                if (why == null && walk.Has("back")) leg.Reverse();
                                if (why == null && legs.TryGetValue(key, out List<double[]> other)) leg = Player.Flat(leg[leg.Count - 1], other[0]) < Player.Flat(other[other.Count - 1], leg[0]) ? leg.Concat(other).ToList() : other.Concat(leg).ToList();
                                legs[key] = leg;
                                if (why == null) continue;
                                TestContext.Out.WriteLine("castle: the leg " + key + " is left to the body: " + why);
                            }
                            // (a drop, or a ladder steeper than the walk's rule: its line alone; the floors are found by the body)
                            var line = new List<double[]>();
                            for (int i = 1; i < points.Count; i++)
                            {
                                int parts = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(Math.Pow(points[i][0] - points[i - 1][0], 2) + Math.Pow(points[i][1] - points[i - 1][1], 2)) / (list == "drops" ? 100 : 0.1)));
                                for (int k = i == 1 ? 0 : 1; k <= parts; k++) line.Add(new[] { points[i - 1][0] + (points[i][0] - points[i - 1][0]) * k / parts, double.NaN, points[i - 1][1] + (points[i][1] - points[i - 1][1]) * k / parts });
                            }
                            line[0][1] = floor;
                            for (int i = 1; list == "walks" && i < line.Count; i++) line[i][1] = Terrain.FloorAt(ground, line[i][0], line[i][2], line[i - 1][1] + Spec.StepUp);
                            legs[key] = line;
                        }
            }
            return legs;
        });

        private sealed class Player
        {
            public readonly StoryRun Run;
            public readonly StoryStage Stage;
            public readonly List<string> Log = new List<string>();
            public readonly bool Watched;
            public string Stuck;
            public double Seconds, Metres, Pace = 0.85;
            private double[] _was;
            private readonly Think _fight;

            public Player(bool watched, uint seed)
            {
                Watched = watched;
                Stage = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), seed);
                Run = StoryRun.Begin(Level, Stage);
                if (watched) _fight = (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 });
                Blind();
            }

            /// <summary>Alone in the place, every door of it open.</summary>
            public Player(StoryPlace empty, bool low)
            {
                Stage = new StoryStage(StoryFiles.Tables, Level, empty, StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
                Run = StoryRun.Begin(Level, Stage);
                foreach (StoryLink link in Level.Links) { if (link.Flag != null) Run.Facts.Flags.Add(link.Flag); if (link.Needs.AsksItem()) Run.Facts.Marks.Add("unlocked." + link.Key); }
                Run.Facts.Flags.Add("gate_open");
                if (StoryClock.Tide(Level, Run.Facts) == "low" != low) StoryClock.Pass(Run.Facts, 1);
                Stage.Make(Run.Facts, null, 0);
                Stage.KeepDoors(Run.Facts);
            }

            internal static readonly Dictionary<string, double> EndedAt = new Dictionary<string, double>();
            public Dictionary<string, double> Ended => EndedAt;
            public readonly List<string> Trace = new List<string>();

            public void Put(double[] at, double floor) { Fighters.PlaceOnFloor(Me, at[0], at[2], Terrain.FloorAt(Ground, at[0], at[2], floor + 0.3), 0); Advance(0.4); }

            public string Leg(List<double[]> leg, string what) { Along(leg, null, 0.4, what); return Stuck; }

            public Fighter Me => Stage.World.Fighters[0];
            public double[] At => new[] { Me.X[P.Pelvis * 3], FloorUnder(Me), Me.X[P.Pelvis * 3 + 2] };
            private TerrainData Ground => Stage.World.Arena.Terrain;
            private double FloorUnder(Fighter f) => Terrain.FloorAt(Ground, f.X[P.Pelvis * 3], f.X[P.Pelvis * 3 + 2], f.X[P.Pelvis * 3 + 1]);

            // The watch at its posts, in the way as bodies are, and seeing nothing: where its eyes are not what is asked.
            private void Blind() { if (!Watched) foreach (StoryMind mind in Stage.Minds.Minds) if (!mind.Follows) mind.State = "dead"; }

            public string Where() { double[] at = At, plan = StorySpace.Plan(at[0], at[2]); return plan[0].ToString("0.0") + "," + plan[1].ToString("0.0") + " floor " + at[1].ToString("0.0") + " in " + Run.Facts.Area; }

            public void Advance(double seconds)
            {
                Hacs.Sim.Engine.Sim.Advance(Stage.World, seconds, Stage.Thinker(Run, _fight));
                Seconds += seconds;
                double[] at = At;
                if (_was != null) Metres += Math.Min(3, Math.Sqrt((at[0] - _was[0]) * (at[0] - _was[0]) + (at[2] - _was[2]) * (at[2] - _was[2])));
                _was = at;
                if (Run.Down && Stuck == null) Stuck = "struck down at " + Where() + ": " + string.Join(" | ", Stage.World.Events.Skip(Math.Max(0, Stage.World.Events.Count - 6)).Select(e => e.Time.ToString("0.0") + " " + e.Kind + " " + e.StoredFighter + ">" + e.StoredAttacker + " " + string.Join("/", e.Effects ?? new List<string>())));
            }

            private void Halt() { Me.Driven = true; Me.Move = 0; Me.GoTo = null; }

            // Along points ([x, floor, z]) till the last or `until`; with the freed man, who is waited for.
            private bool Along(List<double[]> way, Func<bool> until, double near, string what)
            {
                int at = 0;
                double left = double.NaN, idle = 0, waited = 0;
                while (Stuck == null)
                {
                    if (until != null && until()) { Halt(); return true; }
                    while (at < way.Count && Flat(At, way[at]) < (at == way.Count - 1 ? near : 0.45)) { at++; left = double.NaN; }
                    if (at >= way.Count) { Halt(); return until == null; }
                    string behind = Lagging();
                    if (behind != null) { Halt(); Advance(0.2); if ((waited += 0.2) > 90) Stuck = behind + " does not come along: he is " + Of(behind) + ", the player " + Where() + ", " + what; continue; }
                    waited = 0;
                    double far = Flat(At, way[at]);
                    if (!(far > left - 0.08)) { left = far; idle = 0; }
                    else if ((idle += 0.2) > 20) Stuck = "stuck at " + Where() + " before " + Say(way[at]) + ", " + what + " (" + Me.State + ")";
                    Me.Driven = true; Me.Walking = true; Me.Move = Pace; Me.GoTo = new[] { way[at][0], 0, way[at][2] };
                    Advance(0.2);
                    if (Stage.Place.Men.Count == 0) { double[] plan = StorySpace.Plan(Me.X[P.Pelvis * 3], Me.X[P.Pelvis * 3 + 2]); Trace.Add(plan[0].ToString("0.0") + "/" + plan[1].ToString("0.0") + "/" + Me.X[P.Pelvis * 3 + 1].ToString("0.0") + (Me.Stoops > 0.02 ? "s" : "") + (Me.State == "up" ? "" : Me.State)); }
                }
                return false;
            }

            private string Lagging()
            {
                foreach (StoryAction deed in Level.Actions)
                    if (deed.Follows && Run.Facts.Flags.Contains(deed.Sets) && !Run.Facts.Dead.Contains(deed.Of) && Stage.Man(deed.Of) is Fighter man)
                    {
                        double[] his = { man.X[P.Pelvis * 3], 0, man.X[P.Pelvis * 3 + 2] };
                        if (Flat(At, his) > 6 || Math.Abs(man.X[P.Pelvis * 3 + 1] - Me.X[P.Pelvis * 3 + 1]) > 3) return deed.Of;
                    }
                return null;
            }

            private string Of(string id) { Fighter man = Stage.Man(id); double[] plan = StorySpace.Plan(man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2]); return plan[0].ToString("0.0") + "," + plan[1].ToString("0.0") + " hips " + man.X[P.Pelvis * 3 + 1].ToString("0.0") + " " + man.State; }
            private static string Say(double[] at) { double[] plan = StorySpace.Plan(at[0], at[2]); return plan[0].ToString("0.0") + "," + plan[1].ToString("0.0") + " floor " + at[1].ToString("0.0"); }
            internal static double Flat(double[] a, double[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[2] - b[2]) * (a[2] - b[2]));

            /// <summary>The way on the solids from where he stands to within `near` of a place on its floor (A*, a quarter of a metre's grid), its corners only; null where there is none.</summary>
            private List<double[]> Find(double[] to, double near)
            {
                const double cell = 0.25;
                TerrainData ground = Ground;
                double[] from = At;
                (int, int, int) Key(double[] p) => ((int)Math.Round((p[0] - from[0]) / cell), (int)Math.Round((p[2] - from[2]) / cell), (int)Math.Round(p[1] / 0.6));
                var cost = new Dictionary<(int, int, int), double>();
                var back = new Dictionary<(int, int, int), (int, int, int)>();
                var at = new Dictionary<(int, int, int), double[]>();
                var open = new SortedSet<(double Far, int Turn, (int, int, int) Key)>();
                int turn = 0;
                var start = Key(from);
                cost[start] = 0; at[start] = from; open.Add((Flat(from, to), turn++, start));
                var done = new HashSet<(int, int, int)>();
                while (open.Count > 0 && done.Count < 120000)
                {
                    var first = open.Min;
                    open.Remove(first);
                    var key = first.Key;
                    if (!done.Add(key)) continue;
                    double[] here = at[key];
                    if (Flat(here, to) <= near && (double.IsNaN(to[1]) || Math.Abs(here[1] - to[1]) < 0.7))
                    {
                        var path = new List<double[]>();
                        for (var k = key; ; k = back[k]) { path.Add(at[k]); if (k == start) break; }
                        path.Reverse();
                        // (string pulled tight: on from each corner to the furthest point walked straight)
                        var tight = new List<double[]>();
                        for (int i = 0; i < path.Count - 1;)
                        {
                            int j = i + 1;
                            while (j + 1 < path.Count && j - i < 40 && Straight(path[i], path[j + 1])) j++;
                            tight.Add(path[j]);
                            i = j;
                        }
                        if (tight.Count == 0) tight.Add(here);
                        return tight;
                    }
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if (dx == 0 && dz == 0) continue;
                            double floor = here[1];
                            bool ok = true;
                            for (int h = 1; h <= 2 && ok; h++) ok = Steps(ground, here[0] + dx * cell * h / 2, here[2] + dz * cell * h / 2, ref floor);
                            if (!ok || (_round != null && Before(_round, here[0] + dx * cell, here[2] + dz * cell))) continue;
                            var next = new[] { here[0] + dx * cell, floor, here[2] + dz * cell };
                            var k = Key(next);
                            double c = cost[key] + cell * Math.Sqrt(dx * dx + dz * dz);
                            if (cost.TryGetValue(k, out double was) && was <= c) continue;
                            cost[k] = c; back[k] = key; at[k] = next;
                            open.Add((c + Flat(next, to), turn++, k));
                        }
                }
                return null;
            }

            // The man he goes round behind: not within three metres of his face.
            private Fighter _round;
            private static bool Before(Fighter man, double x, double z)
            {
                double dx = x - man.X[P.Pelvis * 3], dz = z - man.X[P.Pelvis * 3 + 2], apart = Math.Sqrt(dx * dx + dz * dz);
                return apart < 2.8 && Math.Cos(man.Yaw) * dx - Math.Sin(man.Yaw) * dz > -0.3 * apart;
            }

            // (a low head of a stair he stoops under; and the tread after next is met with a foot already up)
            private static bool Steps(TerrainData ground, double x, double z, ref double floor)
            {
                double next = Terrain.FloorAt(ground, x, z, floor + Spec.StepUp);
                if (double.IsInfinity(next) || floor - next > Spec.ReachDown * 0.6) return false;
                var body = new[] { x, z };
                if (Terrain.PushOut(StoryFiles.Tables.Config, ground, body, Spec.BodyRadius, next, next + Spec.BodyHeight - 0.3, Spec.StepUp + 0.25) && Math.Sqrt((body[0] - x) * (body[0] - x) + (body[1] - z) * (body[1] - z)) > 0.04) return false;
                floor = next;
                return true;
            }

            private bool Straight(double[] a, double[] b)
            {
                double floor = a[1], length = Flat(a, b);
                int count = Math.Max(1, (int)Math.Ceiling(length / 0.1));
                for (int k = 1; k <= count; k++) if ((_round != null && Before(_round, a[0] + (b[0] - a[0]) * k / count, a[2] + (b[2] - a[2]) * k / count)) || !Steps(Ground, a[0] + (b[0] - a[0]) * k / count, a[2] + (b[2] - a[2]) * k / count, ref floor)) return false;
                return Math.Abs(floor - b[1]) < 0.3;
            }

            private bool To(double[] to, double near, Func<bool> until, string what)
            {
                if (Stuck != null) return false;
                if (until != null && until()) return true;
                if (until == null && Flat(At, to) <= near && (double.IsNaN(to[1]) || Math.Abs(At[1] - to[1]) < 1.2)) return true;
                List<double[]> way = Find(to, near);
                if (way == null) { Stuck = "no way from " + Where() + " to " + Say(to) + ", " + what; return false; }
                return Along(way, until, near, what);
            }

            private StoryMove Offered(StoryMoveKind kind, string id) { StoryMove move = Run.Context(); return move != null && move.Kind == kind && (kind == StoryMoveKind.Leave || (kind == StoryMoveKind.Walk ? move.Link.Key : move.Id) == id) ? move : null; }

            /// <summary>Goes to where a thing is done and does it with the one context key, doing first what else the key offers there.</summary>
            public void Do(StoryMoveKind kind, string id)
            {
                if (Stuck != null) return;
                string word = kind == StoryMoveKind.Walk ? "open" : kind == StoryMoveKind.Take ? "take" : kind == StoryMoveKind.Look ? "look" : kind == StoryMoveKind.Act ? "act" : kind == StoryMoveKind.Leave ? "leave" : "rest", what = word + " " + id;
                string on = kind == StoryMoveKind.Take ? Level.Items.Find(i => i.Id == id).Carrier : kind == StoryMoveKind.Act ? Level.Actions.Find(a => a.Id == id).Of : null;
                double[] to = null;
                double near = 0.3;
                // (to a man where he is now, asked again at each try: behind his back to empty his belt)
                void ToHim()
                {
                    Fighter man = Stage.Man(on);
                    double back = kind == StoryMoveKind.Take ? 0.95 : 0;
                    to = new[] { man.X[P.Pelvis * 3] - Math.Cos(man.Yaw) * back, FloorUnder(man), man.X[P.Pelvis * 3 + 2] + Math.Sin(man.Yaw) * back };
                    near = kind == StoryMoveKind.Act ? 1.5 : 0.2;
                }
                Pace = on != null && kind == StoryMoveKind.Take ? 0.5 : 0.85;
                if (on != null && kind == StoryMoveKind.Take && !Watched)
                {
                    // (his watch on again, at his post as the night has him: he is come up behind, and hears a step that is not quiet; how he is got round is StoryKeysTests')
                    Fighter man = Stage.Man(on);
                    StoryMind mind = Stage.Minds.Of(on);
                    double[] behind = { mind.Post[0] - Math.Cos(mind.Facing) * 1.9, mind.Post[1], mind.Post[2] + Math.Sin(mind.Facing) * 1.9 };
                    To(behind, 0.4, null, what + ", round behind him");
                    if (Stuck != null) return;
                    mind.State = "post";
                    Fighters.PlaceOnFloor(man, mind.Post[0], mind.Post[2], mind.Post[1], mind.Facing);
                }
                if (on != null) ToHim();
                else
                {
                    StorySpot spot = Stage.Place.Spots.Find(s => s.Kind == word && (kind == StoryMoveKind.Leave || s.Id == id) && (s.Area == null || s.Area == Run.Facts.Area));
                    if (spot == null) { Stuck = "nowhere to " + what + " in " + Run.Facts.Area; return; }
                    double floor = spot.Y != null ? Terrain.FloorAt(Ground, spot.At[0], spot.At[1], spot.Y.Value + 0.5) : double.NaN;
                    to = new[] { spot.At[0], floor, spot.At[1] };
                    near = Math.Min(0.8, spot.Reach * 0.6);
                }
                for (int others = 0; others < 6 && Stuck == null; others++)
                {
                    if (on != null) ToHim();
                    _round = on != null && kind == StoryMoveKind.Take ? Stage.Man(on) : null;
                    To(to, near, () => Offered(kind, id) != null, what);
                    _round = null;
                    if (Stuck != null) return;
                    if (on != null && kind == StoryMoveKind.Act && !Watched)
                    {
                        // (the one in the iron is calm, as with the bowl before him, or beaten down: how that is come by is StoryKeysTests' and StoryHandsTests')
                        Fighter man = Stage.Man(on);
                        Stage.Minds.Of(on).State = "post";
                        if (Flat(At, new[] { man.X[P.Pelvis * 3], 0, man.X[P.Pelvis * 3 + 2] }) > 1.7) Fighters.PlaceOnFloor(man, Me.X[P.Pelvis * 3] + 1.2, Me.X[P.Pelvis * 3 + 2], FloorUnder(Me), 0);
                    }
                    else Advance(0.2);
                    StoryMove move = Run.Context();
                    if (move == null && others < 5) continue;
                    if (move == null) { Stuck = "the key offers nothing at " + Where() + " to " + what + (on != null ? ", he is at " + Of(on) + " " + Stage.Man(on).Yaw.ToString("0.0") + " " + Stage.Minds.Of(on)?.State : ""); return; }
                    Run.Do(move);
                    if (move.Kind == kind && (kind == StoryMoveKind.Leave || (kind == StoryMoveKind.Walk ? move.Link.Key : move.Id) == id)) { Log.Add(Seconds.ToString("0") + " s " + what); Blind(); return; }
                }
                if (Stuck == null) Stuck = "the key never comes to " + what + " at " + Where();
            }

            public void Rest()
            {
                string fire = Run.Facts.Area, before = StoryClock.Tide(Level, Run.Facts);
                int dead = Run.Facts.Dead.Count;
                Do(StoryMoveKind.Rest, fire);
                if (Stuck != null) return;
                Blind();
                _was = null;
                Assert.That(StoryClock.Tide(Level, Run.Facts), Is.Not.EqualTo(before), "a rest turns the tide");
                Assert.That(Run.Facts.Dead.All(id => StoryRules.StaysDead(Level, Run.Facts, id)), Is.True, "the watch is relieved");
                foreach (StoryMan man in Stage.Place.Men) if (!Run.Facts.Dead.Contains(man.Id) && !man.LiesDead) Assert.That(Stage.Man(man.Id).State, Is.Not.EqualTo("out"), man.Id + " is at his post again");
                Assert.That(Run.Facts.Area, Is.EqualTo(fire));
            }

            /// <summary>From the area he is in into the next by their link.</summary>
            public void Pass(string to)
            {
                string from = Run.Facts.Area;
                StoryLink link = Level.Link(from, to);
                Assert.That(link, Is.Not.Null, from + " to " + to);
                if (Stuck != null) return;
                string what = from + " to " + to;
                if (!StoryRules.StandsOpen(Level, link, Run.Facts) && link.Needs.Tide == null)
                {
                    if (link.LetInAt != null)
                    {
                        // (the gate: the watch's own, opened to the coat after a bell; from within it is the windlass's, turned on the way down)
                        if (from != link.LetInAt) { Stuck = "the gate is shut behind him"; return; }
                        StoryDoor door = Stage.Place.Doors.Find(d => d.Link == link.Key);
                        double[] before = StorySpace.Ground(StorySpace.Plan(door.At[0], door.At[1])[0] - 2, StorySpace.Plan(door.At[0], door.At[1])[1]);
                        To(new[] { before[0], door.Bottom, before[1] }, 0.4, () => StoryRules.StandsOpen(Level, link, Run.Facts), what);
                        if (Stuck == null && !StoryRules.StandsOpen(Level, link, Run.Facts)) { Stuck = "nobody opens the gate"; return; }
                    }
                    else
                    {
                        if (link.Hidden && link.Sign != null && link.SignAt == from && !Run.Facts.Marks.Contains("seen." + link.Sign)) Do(StoryMoveKind.Look, link.Sign);
                        Do(StoryMoveKind.Walk, link.Key);
                    }
                }
                // (quietly where a man stands whose belt he means to empty)
                Pace = Level.Items.Exists(i => i.Carrier != null && i.At.Contains(to) && !Run.Facts.Held.Contains(i.Id)) ? 0.5 : 0.85;
                if (Stuck != null) return;
                List<double[]> leg = Legs.Value[link.Key];
                leg = link.OneWay ? leg : leg.Where((p, i) => i % 4 == 0 || i == leg.Count - 1).ToList();
                if (from != link.A) leg = Enumerable.Reverse(leg).ToList();
                To(leg[0], 0.35, null, what + ", to its beginning");
                Along(leg, null, 0.4, what);
                if (Stuck == null && Run.Facts.Area != to) Stuck = what + " ends in " + Run.Facts.Area + " at " + Where();
                Log.Add(Seconds.ToString("0") + " s " + to);
            }
        }

        private static Player Walked(string way, bool watched, uint seed, out int step)
        {
            var he = new Player(watched, seed);
            List<string> route = Level.Ways[way].ToList();
            // (the gate goes up for the coat only after a bell: back to the fire on the hill with it)
            if (way == "people") route.InsertRange(route.IndexOf("gate"), new[] { "moor", "fiddle" });
            bool Closed(string fire, int i)
            {
                // Whether the tide shuts a way before the next fire.
                for (int k = i; k + 1 < route.Count; k++)
                {
                    if (route[k].StartsWith("!") || route[k + 1].StartsWith("!")) continue;
                    if (k > i && Level.Areas.Find(a => a.Id == route[k]).Fire) return false;
                    StoryLink link = Level.Link(route[k], route[k + 1]);
                    if (link?.Needs.Tide != null) return link.Needs.Tide != StoryClock.Tide(Level, he.Run.Facts);
                }
                return false;
            }
            he.Advance(0.2);
            for (step = 0; step < route.Count && he.Stuck == null; step++)
            {
                string here = route[step];
                if (here.StartsWith("!"))
                {
                    if (here != "!kill") { he.Do(StoryMoveKind.Act, here.Substring(1)); continue; }
                    // (the fight itself is not what is asked here: he has won it)
                    Fighter brother = he.Stage.Man("brother");
                    brother.LastHitBy = 0; brother.State = "out";
                    he.Advance(0.2);
                    continue;
                }
                if (step > 0) he.Pass(here);
                if (he.Stuck != null) break;
                foreach (StoryItem item in Level.Items)
                    if (item.At.Contains(here) && !he.Run.Facts.Held.Contains(item.Id) && (item.Carrier == null || he.Stage.Man(item.Carrier) is Fighter man && he.Stage.Place.AreaAt(man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2], man.X[P.Pelvis * 3 + 1] - 0.9) == here))
                    {
                        he.Do(StoryMoveKind.Take, item.Id);
                        if (item.Id == "coat") he.Run.Facts.Marks.Add("steel_up");
                    }
                bool bell = way == "people" && here == "moor" && he.Run.Facts.Held.Contains("coat") && he.Run.Facts.Bells == 0;
                if (Level.Areas.Find(a => a.Id == here).Fire && (bell || Closed(here, step))) { he.Rest(); he.Run.Facts.Marks.Add("steel_up"); }
                // (the way out is by the gate: its windlass on the way down)
                if (here == "pends" && step + 2 < route.Count && route[step + 1] == "gate" && route[step + 2] == "fiddle") he.Do(StoryMoveKind.Act, "windlass");
            }
            if (he.Stuck == null) he.Do(StoryMoveKind.Leave, null);
            TestContext.Out.WriteLine("castle: " + way + (watched ? ", watched, seed " + seed : "") + ": " + step + " of " + route.Count + " steps, " + he.Metres.ToString("0") + " m in " + he.Seconds.ToString("0") + " s, " + (he.Run.Ended?.Id ?? "no ending") + (he.Stuck != null ? ", STUCK " + he.Stuck + " (holds " + string.Join(" ", he.Run.Facts.Held) + "; the watch: " + string.Join(" | ", he.Stage.Minds.Log.Skip(Math.Max(0, he.Stage.Minds.Log.Count - 6))) + ")" : "") + "; " + string.Join(", ", he.Log));
            return he;
        }

        [Test, Timeout(1800000)]
        public void EveryWrittenWayIsPlayedFromTheHillToItsEnding([Values("sea", "stone", "people")] string way)
        {
            Player he = Walked(way, false, 1, out int _);
            Assert.That(he.Stuck, Is.Null);
            Assert.That(he.Run.Ended?.Id, Is.EqualTo(way == "sea" ? "brother" : way == "stone" ? "branks" : "notrace"));
        }

        /// <summary>Each way between two rooms alone, by a body, both ways, its doors open and the tide as it asks, with nobody else on the rock: where and how he does not come through.</summary>
        [Test, Timeout(3600000)]
        public void EveryWayBetweenTwoRoomsIsWalkedByABody()
        {
            StoryPlace place = StoryPlace.Load(StoryFiles.Content, "dunnottar");
            place.Men.Clear();
            var failed = new List<string>();
            foreach (StoryLink link in Level.Links)
                foreach (bool back in new[] { false, true })
                {
                    if (back && link.OneWay) continue;
                    var he = new Player(place, link.Needs.Tide == "low");
                    List<double[]> leg = Legs.Value[link.Key];
                    double floor = leg[0][1];
                    if (back)
                    {
                        // (from where the way in came out)
                        double[] far = leg[leg.Count - 1];
                        floor = double.IsNaN(far[1]) ? he.Ended[link.Key] : far[1];
                        leg = Enumerable.Reverse(leg).ToList();
                    }
                    he.Put(leg[0], floor);
                    string why = he.Leg(leg.Where((p, i) => link.OneWay || i % 4 == 0 || i == leg.Count - 1).ToList(), link.Key + (back ? " back" : ""));
                    if (!back) he.Ended[link.Key] = he.At[1];
                    if (why == null && he.Run.Facts.Area != (back ? link.A : link.B)) why = "ends in " + he.Run.Facts.Area + " at " + he.Where();
                    if (why != null) { failed.Add(link.Key + (back ? " back: " : ": ") + why); TestContext.Out.WriteLine("castle leg: " + failed[failed.Count - 1] + "; " + string.Join(" ", he.Trace.Skip(Math.Max(0, he.Trace.Count - 3)))); }
                }
            Assert.That(failed, Is.Empty);
        }

        [Test, Timeout(3600000)]
        [Explicit("a measure: how far a man who walks straight on, without looking, comes with the watch awake")]
        public void HowFarAManComesWhoWalksOnWithTheWatchAwake([Values("sea", "stone", "people")] string way, [Values(1u, 2u)] uint seed) => Walked(way, true, seed, out int _);
    }
}
