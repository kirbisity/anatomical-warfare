// A search of houses, by pairs: two men with a light and a spear who go into one house after another, look under and behind things as far as
// their light and their spear reach, talk, come out and take the next, and go on where they left off when a noise has called them away.
// A house is data (its way in, its stops, its way out); a pair is data (its two men and two or three courses through the houses). Which course
// a night has comes from its seed and from how often the player has died, so that a night learnt stays true and is not learnt by heart.
// A hidden man is found by what is there, never by a throw of dice: a searcher's light falls on him and there is a clear line to his eyes;
// or he lies in the place whose cover is lifted, within the light; or the spear goes through where his body is; or he is heard (StoryMinds).
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    /// <summary>
    /// One thing a pair does at one spot. `Do`: "pass" (walk through it), "talk" (stand and talk), "look" (turn and look), "under" (the one with the light kneels and
    /// looks), "listen" (both stand quite still and say nothing: they hear further), "lift" (a mat, a lid, a jar's cover taken off `Box`), "spear" (the other puts his spear in, from `By` to `To`).
    /// </summary>
    public sealed class StoryStop
    {
        public string Do = "pass";
        /// <summary>Where the one with the light stands, [x, z]; where the other stands (null: a step behind him on the way he came).</summary>
        public double[] At, By;
        /// <summary>What is looked at or stabbed at, [x, z], and its height (m).</summary>
        public double[] To;
        public double Y = 0.3;
        public double Seconds;
        /// <summary>They run to it.</summary>
        public bool Run;
        /// <summary>Only on the way from where they stood as the night began, not when the round begins again.</summary>
        public bool Once;
        /// <summary>How briskly they walk to it (a share of a man's walk, as patrol_pace); null: as on every round.</summary>
        public double? Pace;
        /// <summary>The place under the cover that is lifted: a man in it is seen if the light is by.</summary>
        public StoryBox Box;
        /// <summary>The house it belongs to; null: on the way between two.</summary>
        public string House;

        internal static StoryStop Of(DataNode node, string house)
        {
            var stop = new StoryStop { House = house, Do = node["do"].Text(), At = Point(node["at"]) };
            if (node.Has("by")) stop.By = Point(node["by"]);
            if (node.Has("to")) stop.To = Point(node["to"]);
            if (node.Has("y")) stop.Y = node["y"].Number();
            if (node.Has("run")) stop.Run = node["run"].Bool();
            if (node.Has("once")) stop.Once = node["once"].Bool();
            if (node.Has("pace")) stop.Pace = node["pace"].Number();
            if (node.Has("box")) stop.Box = StoryPlace.Box(node["box"]);
            stop.Seconds = node.Has("seconds") ? node["seconds"].Number() : stop.Do == "pass" ? 0 : 3;
            if (stop.Do != "pass" && stop.Do != "talk" && stop.Do != "listen" && stop.Do != "look" && stop.Do != "under" && stop.Do != "lift" && stop.Do != "spear") throw new FormatException(node.Path + ": a search has no " + stop.Do);
            if ((stop.Do == "look" || stop.Do == "under" || stop.Do == "spear") && stop.To == null) throw new FormatException(node.Path + ": " + stop.Do + " needs a point to look at (to)");
            if (stop.Do == "lift" && stop.Box == null) throw new FormatException(node.Path + ": lift needs a box");
            return stop;
        }

        /// <summary>A point of the plan in the simulation's ground.</summary>
        internal static double[] Point(DataNode node) => StoryPlace.Point(node);
    }

    /// <summary>A house as a search takes it: the way in from the street, the stops, the way out.</summary>
    public sealed class StoryHouse
    {
        public string Id;
        public readonly List<double[]> In = new List<double[]>(), Out = new List<double[]>();
        public readonly List<StoryStop> Stops = new List<StoryStop>();

        internal static StoryHouse Of(DataNode node)
        {
            var house = new StoryHouse { Id = node["id"].Text() };
            for (int i = 0; i < node["in"].Count; i++) house.In.Add(StoryStop.Point(node["in"][i]));
            for (int i = 0; i < node["out"].Count; i++) house.Out.Add(StoryStop.Point(node["out"][i]));
            for (int i = 0; i < node["stops"].Count; i++) house.Stops.Add(StoryStop.Of(node["stops"][i], house.Id));
            return house;
        }
    }

    /// <summary>A pair (or one man alone) and its courses: each a list of houses' ids and of points [x, z] on the way between them.</summary>
    public sealed class StorySearchers
    {
        public string Id;
        /// <summary>The one with the light, then the one with the spear.</summary>
        public readonly List<string> Men = new List<string>();
        public readonly List<DataNode> Courses = new List<DataNode>();
        /// <summary>Seconds after the night begins before they set out.</summary>
        public double After;
        /// <summary>At the course's end they begin it again.</summary>
        public bool Again = true;
        /// <summary>
        /// Where a pair that has done its houses stays (its course's last stop: at a fire, say), it has its ears as ever: what it hears brings it back to where that came from, and then to the fire again.
        /// And it talks now and then (s between two words: least, most), so that who waits for it to be gone hears where it is. Null: it stands silent.
        /// </summary>
        public double[] Idles;
        /// <summary>The ground its houses stand on: a cry from there brings a pair that has nothing more to do and idles at its fire (Idles). It hears no better than anybody, for a scream carries over the whole town; the others hear it too, and have their own ground to see to.</summary>
        public StoryBox Quarter;
        /// <summary>Its courses in a night begun again at a fire (an area's id), in place of the night's own; none: the night's own from the place `wakes` names.</summary>
        public readonly Dictionary<string, List<DataNode>> Rested = new Dictionary<string, List<DataNode>>();
        /// <summary>
        /// How long they stand and listen at a door (s: least, most), and how often (0 to 1) they then look into the last room once more in the place of going on. Which it is at which door
        /// is the night's (its seed and its deaths), as the course is. Null: they never listen.
        /// </summary>
        public double[] Listens;
        /// <summary>At which place of its course a pair is when the player wakes at a fire (an area's id): a rest does not stop the search.</summary>
        public readonly Dictionary<string, int> Wakes = new Dictionary<string, int>();

        internal static StorySearchers Of(DataNode node)
        {
            var pair = new StorySearchers { Id = node["id"].Text(), After = node.Has("after") ? node["after"].Number() : 0, Again = !node.Has("again") || node["again"].Bool() };
            StoryLevel.Texts(node["men"], pair.Men);
            for (int i = 0; i < node["courses"].Count; i++) pair.Courses.Add(node["courses"][i]);
            if (node.Has("listens")) pair.Listens = StoryPlace.Numbers(node["listens"]);
            if (node.Has("idles")) pair.Idles = StoryPlace.Numbers(node["idles"]);
            if (node.Has("quarter")) pair.Quarter = StoryPlace.Box(node["quarter"]);
            if (node.Has("rested")) foreach (KeyValuePair<string, DataNode> rest in node["rested"].Members) // js-for-of
            {
                var courses = new List<DataNode>();
                for (int i = 0; i < rest.Value.Count; i++) courses.Add(rest.Value[i]);
                pair.Rested[rest.Key] = courses;
            }
            if (node.Has("wakes")) foreach (KeyValuePair<string, DataNode> wake in node["wakes"].Members) pair.Wakes[wake.Key] = wake.Value.Int();
            return pair;
        }
    }

    /// <summary>A pair at work: where it is in its course. The men are the minds' while they are unaware; a man called away takes it up again when he comes back.</summary>
    public sealed class StorySearch
    {
        public readonly StorySearchers Pair;
        public readonly int Course;
        public readonly List<StoryStop> Stops = new List<StoryStop>();
        /// <summary>For each place of the course, the first of its stops.</summary>
        public readonly List<int> Places = new List<int>();
        public int At;
        /// <summary>When both had come to the stop they are at; NaN: not yet.</summary>
        public double Began = double.NaN;
        /// <summary>What it did, newest last (at most 200): "time id what".</summary>
        public readonly List<string> Log = new List<string>();
        /// <summary>The house they are in or stand before; null: between two.</summary>
        public string House => Done ? null : Stops[At].House;
        public bool Done => At >= Stops.Count;

        private double _setOut, _legFrom, _wordNext, _left = double.NaN, _nearer;
        // (the second man's place on the way: he goes by the same points as the first; and since when each of the two has been close to a point without the next lying open)
        private int _behind = -1, _stalls;
        /// <summary>How far the second man keeps behind the first (m).</summary>
        private const double Behind = 1.3;
        private double _secondLeft = double.NaN, _secondNearer;
        private readonly double[] _close = { double.NaN, double.NaN };
        private bool _acted;

        public StorySearch(StorySearchers pair, StoryPlace place, int turn, double now, string wake)
        {
            Pair = pair;
            bool rested = wake != null && pair.Rested.ContainsKey(wake);
            List<DataNode> courses = rested ? pair.Rested[wake] : pair.Courses;
            Course = ((turn % courses.Count) + courses.Count) % courses.Count;
            DataNode course = courses[Course];
            for (int i = 0; i < course.Count; i++)
            {
                Places.Add(Stops.Count);
                if (course[i].IsObject) { Stops.Add(StoryStop.Of(course[i], course[i].Has("house") ? course[i]["house"].Text() : null)); continue; }
                if (!course[i].IsString) { Stops.Add(new StoryStop { At = StoryStop.Point(course[i]) }); continue; }
                StoryHouse house = place.Searched.Find(h => h.Id == course[i].Text()) ?? throw new FormatException(course[i].Path + ": no house " + course[i].Text());
                for (int k = 0; k < house.In.Count; k++) Stops.Add(new StoryStop { At = house.In[k], House = house.Id, Do = k == 0 ? "talk" : "pass", Seconds = k == 0 ? 5 : 0 });
                Listen(turn, 0.6);
                Stops.AddRange(house.Stops);
                Listen(turn, 0.5);
                for (int k = 0; k < house.Out.Count; k++) Stops.Add(new StoryStop { At = house.Out[k], House = house.Id, Do = k == house.Out.Count - 1 ? "talk" : "pass", Seconds = k == house.Out.Count - 1 ? 2 : 0 });
            }
            _setOut = wake != null ? now : now + pair.After;
            if (wake != null && !rested && pair.Wakes.TryGetValue(wake, out int from)) At = from < Places.Count ? Places[from] : Stops.Count;     // (past its last place: it is over by then)
            _legFrom = _setOut;
        }

        // They stand and listen where they have come to, at some doors and not at others; and at some of these they go back to what they looked at last.
        private void Listen(int turn, double often)
        {
            if (Pair.Listens == null || Stops.Count == 0) return;
            uint draw = unchecked((uint)(turn * 7919 + Stops.Count * 104729 + Pair.Id.Length * 31 + 17));
            unchecked { draw ^= draw << 13; draw ^= draw >> 17; draw ^= draw << 5; draw *= 2654435761u; }
            if ((draw & 1023) / 1024.0 >= often) return;
            StoryStop last = Stops[Stops.Count - 1];
            Stops.Add(new StoryStop { Do = "listen", At = last.At, To = last.To, House = last.House, Seconds = Pair.Listens[0] + (Pair.Listens[1] - Pair.Listens[0]) * ((draw >> 10 & 1023) / 1024.0) });
            if (Pair.Listens.Length > 2 && last.Do != "pass" && last.Do != "talk" && (draw >> 20 & 1023) / 1024.0 < Pair.Listens[2]) Stops.Add(last);
        }

        /// <summary>Whether they stand and listen now.</summary>
        public bool Listening => !Done && !double.IsNaN(Began) && Stops[At].Do == "listen";

        // What the pair does now, once a look; before the men are moved (Move).
        internal void Step(World world, StoryMinds minds)
        {
            if (Done) { Idle(world, minds); return; }
            if (world.Time < _setOut) return;
            StoryMind first = Working(minds, 0), second = Working(minds, 1);
            StoryMind lead = first ?? second;
            // (Both called away: the stop is begun again when one is back.)
            if (lead == null) { Began = _left = double.NaN; _legFrom = world.Time; return; }
            StoryStop stop = Stops[At];
            Fighter man = world.Fighters[lead.Fighter];
            if (second != null) Follow(world, world.Fighters[second.Fighter]); else _behind = -1;
            if (double.IsNaN(Began))
            {
                bool here = lead == first ? There(world, man, At, 0) : StoryMinds.Flat(man, Spot(1)) < (stop.By != null ? 0.75 : Behind + 0.2);
                bool both = first == null || second == null || stop.Do == "pass" || StoryMinds.Flat(world.Fighters[second.Fighter], Spot(1)) < (stop.By != null ? 0.75 : stop.Do == "spear" ? Behind + 0.4 : Behind + 0.9) || world.Time - _legFrom > 25;
                if (here && both)
                {
                    Began = world.Time;
                    _acted = false;
                    _wordNext = world.Time;
                    if (stop.Do != "pass") Note(world, stop.Do + " " + (stop.House ?? "on the way"));
                    return;
                }
                // (Something stands in the way: no nearer for a good while, they go on to the next; a course that is sound never does this.)
                double left = StoryMinds.Flat(man, Spot(lead == first ? 0 : 1));
                if (!(left > _left - 0.5)) { _left = left; _nearer = world.Time; }
                else if (world.Time - _nearer > 30) { Note(world, "stuck before stop " + At); Next(world); }
                return;
            }
            double since = world.Time - Began;
            if (stop.Do == "talk" && world.Time >= _wordNext)
            {
                minds.Speak(world, man);
                _wordNext = world.Time + 1.7;
            }
            if (!_acted && since >= stop.Seconds * 0.4)
            {
                _acted = true;
                if (stop.Do == "lift") { minds.Sounds.Make(world, "mats", man, minds.Config.Rummage); Lifted(world, minds, lead, man, stop); }
                else if (stop.Do == "under") minds.Sounds.Make(world, "kneel", man, minds.Config.Rummage * 0.6);
                else if (stop.Do == "spear") Thrust(world, minds, second ?? lead, stop);
            }
            if (since >= stop.Seconds) Next(world);
        }

        // At their fire, their houses done: a word now and then, while they are there and nothing has called them away.
        private void Idle(World world, StoryMinds minds)
        {
            if (Pair.Idles == null) return;
            StoryMind mind = Working(minds, 0) ?? Working(minds, 1);
            if (mind == null) { _wordNext = world.Time + Pair.Idles[0]; return; }
            if (world.Time < _wordNext) return;
            minds.Speak(world, world.Fighters[mind.Fighter]);
            // (by the night's own numbers, no dice: another span after each word)
            _words++;
            _wordNext = world.Time + Pair.Idles[0] + (Pair.Idles[1] - Pair.Idles[0]) * ((_words * 7 + Course * 3) % 10 / 9.0);
        }
        private int _words;

        /// <summary>
        /// A cry from its quarter while it idles at its fire: it runs back the way it came, as far as the place of its course nearest to it, looks about there for a while, and goes to the fire again. By the ways it
        /// knows, for a man does not run through houses.
        /// </summary>
        internal void Called(World world, double x, double z)
        {
            if (!Done || Pair.Idles == null || Pair.Quarter == null || !Pair.Quarter.Holds(x, z, 0)) return;
            // (by the lanes and to the gates: not once more through every room between)
            bool Way(int i) => Stops[i].House == null || i == 0 || Stops[i - 1].House != Stops[i].House || i + 1 >= _end || Stops[i + 1].House != Stops[i].House;
            int near = -1, end = _end >= 0 ? _end : (_end = Stops.Count);
            double least = double.PositiveInfinity;
            for (int i = 0; i < end; i++)
            {
                if (!Way(i)) continue;
                double dx = Stops[i].At[0] - x, dz = Stops[i].At[1] - z, far = dx * dx + dz * dz;
                // (of two as near, the later: the shorter way back)
                if (far <= least + 0.25) { least = Math.Min(least, far); near = i; }
            }
            if (near < 0) return;
            if (Stops.Count > end) Stops.RemoveRange(end, Stops.Count - end);
            At = Stops.Count;
            for (int i = end - 2; i >= near; i--) if (Way(i)) Stops.Add(new StoryStop { At = Stops[i].At, Run = true });
            Stops.Add(new StoryStop { Do = "look", At = Stops[near].At, To = new[] { x, z }, Seconds = 12 });
            for (int i = near + 1; i < end - 1; i++) if (Way(i)) Stops.Add(new StoryStop { At = Stops[i].At });
            Stops.Add(Stops[end - 1]);
            Began = _left = double.NaN;
            _behind = -1;
            _legFrom = world.Time;
            Note(world, "called back by a cry");
        }
        // (how many of its stops are its course's own; -1: all of them)
        private int _end = -1;

        // Where a stop has this man: the second at his own place, where it gives him one.
        private double[] Point(int at, int which) => which == 1 && Stops[at].By != null ? Stops[at].By : Stops[at].At;

        // Whether a man has come to a stop of the course so that he can go on from it: at it, or near it and the straight way to the next is free for his shoulders and level for his feet. (He turned
        // three quarters of a metre before each point, cut the corner and stood against the door post, or still below the step the point lies on.)
        private bool There(World world, Fighter man, int at, int which)
        {
            double left = StoryMinds.Flat(man, Point(at, which));
            if (left >= 0.75) { _close[which] = double.NaN; return false; }
            if (left < 0.2 || at + 1 >= Stops.Count || StoryTrail.Open(world, man, Point(at + 1, which))) { _close[which] = double.NaN; return true; }
            if (double.IsNaN(_close[which])) _close[which] = world.Time;
            if (world.Time - _close[which] < 4) return false;
            // (a step below it he is not there, however long he stands: the next edge would be too high for him)
            double[] spot = Point(at, which);
            double lift = man.Lift ?? 0, floor = world.Arena?.Terrain == null ? lift : Hacs.Sim.Physics.Terrain.FloorAt(world.Arena.Terrain, spot[0], spot[1], lift + 0.6);
            if (floor > lift + 0.15) return false;
            _close[which] = double.NaN;
            return true;
        }

        // The first stands and does something on that very point: the second is close enough.
        private bool Held(Fighter second)
        {
            double dx = Stops[_behind].At[0] - Stops[At].At[0], dz = Stops[_behind].At[1] - Stops[At].At[1];
            return Stops[_behind].By == null && dx * dx + dz * dz < 0.16 && StoryMinds.Flat(second, Stops[At].At) < Behind + 0.2;
        }

        // The second man past the points the first has passed, one after the other.
        private void Follow(World world, Fighter second)
        {
            // (begun, taken up from a save, or back from elsewhere: from where they are now)
            if (_behind < 0 || _behind > At) _behind = At;
            while (_behind < At && (There(world, second, _behind, 1) || Held(second))) { _behind++; _stalls = 0; _secondLeft = double.NaN; }
            if (_behind >= At) return;
            double left = StoryMinds.Flat(second, Point(_behind, 1));
            if (!(left > _secondLeft - 0.3)) { _secondLeft = left; _secondNearer = world.Time; }
            // (held up: back to the point before and again; and the third time he lets it be and goes to the other)
            else if (world.Time - _secondNearer > 5) { _behind = ++_stalls > 3 ? At : Math.Max(0, _behind - 1); if (_stalls > 3) _stalls = 0; _secondLeft = double.NaN; }
        }

        private void Next(World world)
        {
            At += 1;
            Began = _left = double.NaN;
            _legFrom = world.Time;
            if (Done && Pair.Again) { At = 0; while (At < Stops.Count - 1 && Stops[At].Once) At++; }
        }

        // Where a man of the pair stands at this stop: the light at the spot, the other a step behind on the way they came, or where the stop has him.
        private double[] Spot(int which)
        {
            StoryStop stop = Stops[At];
            if (which == 0) return stop.At;
            if (stop.By != null) return stop.By;
            // (on the same line as the first, and short of him by Step: Behind)
            return stop.At;
        }

        /// <summary>A man of the pair moved: to his place, or standing at it turned to what is looked at.</summary>
        internal void Move(World world, StoryMinds minds, StoryMind mind, Fighter fighter)
        {
            mind.Kneels = false;
            if (Done || world.Time < _setOut)
            {
                double[] fire = Done && Pair.Idles != null && Stops.Count > 0 ? Stops[Stops.Count - 1].To : null;
                StoryMinds.Stand(fighter, fire == null ? mind.Facing : Math.Atan2(-(fire[1] - StoryMinds.Z(fighter)), fire[0] - StoryMinds.X(fighter)));
                return;
            }
            int which = Math.Max(0, Pair.Men.IndexOf(mind.Id));
            StoryStop stop = Stops[At];
            bool behind = which == 1 && _behind >= 0 && _behind < At;
            double[] spot = behind ? Point(_behind, 1) : Spot(which);
            // (on the way each goes up to the point, till the pair is told to go on; who stands and does something stands off it as before)
            double near = (behind || which == 0 && stop.Do != "pass") && double.IsNaN(_close[which]) ? 0.6 : behind || which == 0 ? 0.1 : stop.By != null ? 0.6 : Behind;
            // (the second has got past the first, on a stair say, and would wait for him in his way: he goes on to the point itself, and the first can follow)
            if (which == 1 && !behind && stop.By == null && double.IsNaN(Began) && world.Time - _nearer > 3 && minds.Of(Pair.Men[0]) is StoryMind one
                && StoryMinds.Flat(fighter, spot) + 0.3 < StoryMinds.Flat(world.Fighters[one.Fighter], spot)) near = 0.15;
            if (StoryMinds.Flat(fighter, spot) > near) { StoryMinds.Go(fighter, spot, stop.Run ? minds.Config.SearchPace : stop.Pace ?? minds.Config.PatrolPace, stop.Run); return; }
            double[] to = stop.To ?? (At + 1 < Stops.Count ? Stops[At + 1].At : null);
            double yaw = to == null || StoryMinds.Flat(fighter, to) < 0.2 ? fighter.Yaw : Math.Atan2(-(to[1] - StoryMinds.Z(fighter)), to[0] - StoryMinds.X(fighter));
            // (the light is moved about: he looks to either side of it)
            if (stop.Do == "look" && !double.IsNaN(Began)) yaw += Math.Sin((world.Time - Began) * 1.6) * 0.5;
            mind.Kneels = which == 0 && stop.Do == "under" && !double.IsNaN(Began);
            StoryMinds.Stand(fighter, yaw);
        }

        // The cover off: whoever is in that place is in plain sight, if a light is by.
        private static void Lifted(World world, StoryMinds minds, StoryMind mind, Fighter man, StoryStop stop)
        {
            Fighter me = world.Fighters[0];
            if (me.State == "out" || !stop.Box.Holds(StoryMinds.X(me), StoryMinds.Z(me), me.X[P.Pelvis * 3 + 1])) return;
            if (mind.Lantern == null || StoryMinds.Flat(man, new[] { StoryMinds.X(me), StoryMinds.Z(me) }) > mind.Lantern[0]) return;
            minds.Found(world, mind, "lifted the cover off him");
        }

        /// <summary>Whether a spear put in from one point to another ([x, y, z]) goes through a man's body: any of his parts nearer its line than the part is thick.</summary>
        public static bool Pierces(double[] from, double[] to, Fighter man)
        {
            double ux = to[0] - from[0], uy = to[1] - from[1], uz = to[2] - from[2], length = ux * ux + uy * uy + uz * uz;
            for (int i = 0; i * 3 + 2 < man.X.Length; i++)
            {
                double px = man.X[i * 3] - from[0], py = man.X[i * 3 + 1] - from[1], pz = man.X[i * 3 + 2] - from[2];
                double along = length < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (px * ux + py * uy + pz * uz) / length));
                double dx = px - ux * along, dy = py - uy * along, dz = pz - uz * along, thick = man.Radius != null && i < man.Radius.Length ? man.Radius[i] : 0.08;
                if (dx * dx + dy * dy + dz * dz <= (thick + 0.02) * (thick + 0.02)) return true;
            }
            return false;
        }

        private static void Thrust(World world, StoryMinds minds, StoryMind mind, StoryStop stop)
        {
            Fighter man = world.Fighters[mind.Fighter], me = world.Fighters[0];
            minds.Sounds.Make(world, "spear", man, minds.Config.Rummage);
            double x = StoryMinds.X(man), z = StoryMinds.Z(man), hand = man.X[P.Pelvis * 3 + 1] + 0.1;
            double dx = stop.To[0] - x, dz = stop.To[1] - z, far = Math.Sqrt(dx * dx + dz * dz), reach = Hacs.Sim.Physics.Wounding.ReachOf(man);
            if (far < 0.01 || me.State == "out") return;
            double share = Math.Min(1, reach / far);
            if (Pierces(new[] { x, hand, z }, new[] { x + dx * share, hand + (stop.Y - hand) * share, z + dz * share }, me)) minds.Found(world, mind, "the spear found him");
        }

        // The man of that place in the pair, if he is at the search now.
        private StoryMind Working(StoryMinds minds, int which)
        {
            StoryMind mind = which < Pair.Men.Count ? minds.Of(Pair.Men[which]) : null;
            return mind != null && mind.State == "patrol" ? mind : null;
        }

        private void Note(World world, string what)
        {
            if (Log.Count >= 200) Log.RemoveAt(0);
            Log.Add(world.Time.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " " + Pair.Id + " " + what);
        }

        public string ToJson() => "{\"id\": " + StoryFacts.Quote(Pair.Id) + ", \"at\": " + At + ", \"since\": " + DataWrite.NumberText(_legFrom) + ", \"out\": " + DataWrite.NumberText(_setOut) + "}";

        public void Read(DataNode row)
        {
            // (saved on its way back to a cry: it is at its fire again)
            At = Math.Min(row["at"].Int(), Stops.Count);
            _legFrom = row["since"].Number();
            _setOut = row["out"].Number();
            Began = double.NaN;
        }
    }
}
