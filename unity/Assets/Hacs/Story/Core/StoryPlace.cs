// A story's place as data: where each area of the graph lies in the world, the ground and the masonry (the simulation's own solids: slab,
// wall, ramp, stairs), the doors (gates of the stage, one per gated link), the spots where things are taken and done, the lights, the men.
// The file is written in the picture's true plan ([east, north]; facings counter-clockwise from east) and turned into the simulation's
// space once, as it is read, through StorySpace alone.
// From it the stage's definition is made (the simulation's Def, Game/Level/Stage.cs): nothing of the place is in code.
// The file: Assets/StreamingAssets/Content/stories/<id>/place.json.
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    /// <summary>A box on the plan: centre [x, z], size [x, z], and (where given) the heights it holds [low, high].</summary>
    public sealed class StoryBox
    {
        public double[] At;
        public double[] Size;
        public double[] Y;
        /// <summary>A box of ground that sounds (the place's "noise"): how many times as far a step on it is heard as on plain ground (bones 2, soft earth 0.5).</summary>
        public double Loud = 1;
        public string Name;

        public bool Holds(double x, double z, double y) =>
            Math.Abs(x - At[0]) <= Size[0] / 2 && Math.Abs(z - At[1]) <= Size[1] / 2 && (Y == null || (y >= Y[0] && y <= Y[1]));

        public static StoryBox Of(DataNode node) =>
            new StoryBox { At = StoryPlace.Numbers(node["at"]), Size = StoryPlace.Numbers(node["size"]), Y = node.Has("y") ? StoryPlace.Numbers(node["y"]) : null,
                Loud = node.Has("loud") ? node["loud"].Number() : 1, Name = node.Has("name") ? node["name"].Text() : null };
    }

    /// <summary>A door of the world: the gate that stands in a gated link, shut until the link stands open (StoryRules.StandsOpen).</summary>
    public sealed class StoryDoor
    {
        public string Link;
        public string Gate;
        public double[] At;
        public double[] Size;
        public double Yaw;
        public double Bottom;
        public double Top;
        /// <summary>What it is made of where it is not planks (a bricked arch: "brick"); null: a door of planks.</summary>
        public string Stone;
    }

    /// <summary>A spot the hand reaches: a thing to take, a deed, a fire, a door's handle. `Kind`: "take", "act", "rest", "open".</summary>
    public sealed class StorySpot
    {
        public string Kind;
        public string Id;
        public string Area;
        public double[] At;
        public double Reach = 1.6;
        /// <summary>How far the deed is heard when it is done at a man's usual pace (m; a windlass's pawl and chain); 0: silent.</summary>
        public double Loud;
        /// <summary>What the deed moves elsewhere, heard there whatever the hand's care (the portcullis in its grooves at the Gate): [x, z, reach (m)]; null: nothing.</summary>
        public double[] Rings;
        /// <summary>The floor it lies on where others lie over it (a cave's under its roof); null: found by its area's heights.</summary>
        public double? Y;
    }

    /// <summary>A light: it lifts the light of the ground round it (the area's own is the floor), which sight goes by.</summary>
    public sealed class StoryLight
    {
        public double[] At;
        public double Reach;
        public double Lit;
        /// <summary>Its height where it does not stand on the open ground (a candle in a room: it lights only its own floor), and how it is shown ("ember", "lantern", "candle"; null: a lantern on its post).</summary>
        public double? Y;
        /// <summary>How far over that height (or the ground) it hangs, where the file says it (`high`); null: as its kind burns (StoryMinds.Burns).</summary>
        public double? High;
        public string Show;
    }

    /// <summary>A man of the place. `Kind`: "guard" (watches, fights), "thing" (the one in the locked helmet), "servant" (harms nobody).</summary>
    public sealed class StoryMan
    {
        public string Id;
        public string Area;
        public string Preset;
        /// <summary>His own clothes (an outfit's kind and design) and weapon (a style) over the preset's; null: the preset's.</summary>
        public string Outfit, Style;
        /// <summary>His name on the screen, once the player has seen him; null: the preset's.</summary>
        public string Name;
        public int Design;
        public string Kind = "guard";
        public double[] Post;
        public double Facing;
        public List<double[]> Patrol;
        /// <summary>Off watch and asleep: he sees nothing, and wakes at a noise near by, at a shout or at a blow.</summary>
        public bool Sleeps;
        /// <summary>He follows the player's prints in the snow, from this many seconds after the night begins (StoryTracks); null: he does not.</summary>
        public double? Tracks;
        /// <summary>The share of his round's pace at which he follows them (`reads`; StoryTracker.Reads); 1: at his full pace, eyes up.</summary>
        public double Reads = 1;
        /// <summary>How long he warms himself where his round begins (at a fire), each time he comes back to it (`warms`, s).</summary>
        public double Warms;
        /// <summary>He coughs now and then, standing in the cold: between two of them, at least and at most (s); null: he does not.</summary>
        public double[] Coughs;
        /// <summary>He lies there dead from the night's beginning (`lies`: "dead"): no mind, no deed of anybody's.</summary>
        public bool LiesDead;
        /// <summary>What he works at is heard (`work`: a smith's hammer); null: nothing is.</summary>
        public StoryWork Work;
        /// <summary>He harms nobody and nobody fights him: of the household ("servant"), or the leaguer's own ("camp").</summary>
        public bool Grey => Kind == "servant" || Kind == "camp";
        /// <summary>What he wears once he is freed (an outfit, its design, his name); null: he keeps what he has.</summary>
        public string Freed, FreedName;
        public int FreedDesign;
        /// <summary>Where he is at some bells of the day instead of at his post.</summary>
        public List<StoryHour> Hours;
        /// <summary>Where he goes once somebody lets him; null: he stays.</summary>
        public StoryGoes Goes;
        /// <summary>The lantern he carries: [reach (m), lit]: a light that goes where he goes; null: none.</summary>
        public double[] Lantern;
    }

    /// <summary>
    /// The place's sea (a part's `water`): a surface over some boxes of the plan, at a height for each tide by its name; how fast it creeps when the clock moves in play (m/s); and
    /// the height under which a man is lost for good, past every bottom.
    /// </summary>
    public sealed class StoryWater
    {
        public readonly OrderedMap<string, double> Levels = new OrderedMap<string, double>();
        public double Rise = 0.01, Lost = -4;
        public readonly List<StoryBox> Boxes = new List<StoryBox>();
        /// <summary>Where a man may stand cut off by it, how long he waits (s) before it turns for him, and how fast it falls then (m/s).</summary>
        public readonly List<StoryBox> Ledges = new List<StoryBox>();
        public double After = 30, Fall = 0.04;

        public bool Over(double x, double z)
        {
            for (int i = 0; i < Boxes.Count; i++) if (Boxes[i].Holds(x, z, 0)) return true;
            return false;
        }
    }

    /// <summary>A work that is heard: the recorded set, how loud a metre off (dB), the seconds between two spells of it, how many strokes a spell has and the time of one.</summary>
    public sealed class StoryWork
    {
        public string Set;
        public double Level, Least, Most, Beat;
        public int Strokes;
        /// <summary>It does not stop when something troubles him (his breath in a mask).</summary>
        public bool Always;

        internal static StoryWork Of(DataNode node) => new StoryWork
        {
            Set = node["set"].Text(), Level = node["level"].Number(), Least = node["every"][0].Number(), Most = node["every"][1].Number(), Strokes = (int)node["strokes"].Number(), Beat = node["beat"].Number(), Always = node.Has("always") && node["always"].Bool(),
        };
    }

    /// <summary>Where a man goes once a deed is done (`goes`: a door is opened to him): the fact, his way there, a point after a point, and where he stands from then on.</summary>
    public sealed class StoryGoes
    {
        public string When, Area;
        public readonly List<double[]> Way = new List<double[]>();
        public double[] Post, Stood;
        public double After;
        public string StoodIn;
    }

    /// <summary>A man's other post, at some bells of the day.</summary>
    public sealed class StoryHour
    {
        public readonly List<int> Bells = new List<int>();
        public string Area;
        public double[] Post;
        public double Facing;
    }

    public sealed class StoryPlace
    {
        /// <summary>A point of the plan ([east, north] of a file) in the simulation's ground, and a box about one: for the lists of the file that others read (searches, sounds, smoke, the opening).</summary>
        internal static double[] Point(DataNode node) => StorySpace.Ground(node[0].Number(), node[1].Number());

        // What the drawing calls a floor, as the simulation knows ground (Physics/SurfaceTables.cs): for its sound, its cold and a print in it. Its own names stay as they are; a rack of poles is seen through as a fence is.
        private static string Underfoot(string style)
        {
            switch (style)
            {
                case "wood": case "loft": case "burnt": case "post": return "timber";
                case "ondol": case "ash": return "earth";
                case "tiles": return "tile";
                case "rack": return "fence";
                default: return style;
            }
        }

        internal static StoryBox Box(DataNode node)
        {
            StoryBox box = StoryBox.Of(node);
            box.At = StorySpace.Ground(box.At[0], box.At[1]);
            return box;
        }

        /// <summary>It is this bell of the day: each man who has another post at it stands there; the others, and he at every other bell, at their own. And who has been let go stands where he went (`flags`).</summary>
        public void Bell(int bell, ICollection<string> flags)
        {
            for (int i = 0; i < Men.Count; i++)
            {
                StoryMan man = Men[i];
                if (man.Goes != null)
                {
                    bool gone = flags.Contains(man.Goes.When);
                    man.Area = gone ? man.Goes.Area : man.Goes.StoodIn;
                    man.Post = (double[])(gone ? man.Goes.Post : man.Goes.Stood).Clone();
                }
                if (man.Hours == null) continue;
                StoryHour hour = man.Hours.Find(h => h.Bells.Contains(bell)) ?? man.Hours[0];
                man.Area = hour.Area;
                man.Post = (double[])hour.Post.Clone();
                man.Facing = hour.Facing;
            }
        }

        /// <summary>Still water of its own height (a cistern): a footprint, and the heights it holds from its bed to its surface.</summary>
        public readonly List<StoryBox> Pools = new List<StoryBox>();
        /// <summary>The sea a man can go into; null where there is none (what is under the place's `sea` is lost ground).</summary>
        public StoryWater Water;
        public string Id;
        /// <summary>What each of the ground's solids is made of, by its place in the list (null: not said, plain stone).</summary>
        public readonly List<string> Stones = new List<string>();
        /// <summary>Where the place's bell hangs [x, y, z] (a part's `bell`); null: it has none.</summary>
        public double[] Hung;
        public double? Sea;
        public double[] StartAt;
        public double StartFacing;
        /// <summary>He lies at the start (the night finds him on the floor).</summary>
        public bool StartLow;
        /// <summary>How the night begins, where it begins with another's flight; null: it only begins.</summary>
        public StoryOpening Opening;
        public readonly OrderedMap<string, List<StoryBox>> Regions = new OrderedMap<string, List<StoryBox>>();
        /// <summary>Where the rain does not reach: under a floor or a vault (a footprint and the heights it holds; a wall walk over it is open).</summary>
        public readonly List<StoryBox> Covered = new List<StoryBox>();
        /// <summary>The ground that sounds under a foot (bones, gravel, soft earth): boxes with a loudness; elsewhere 1.</summary>
        public readonly List<StoryBox> Noise = new List<StoryBox>();
        public readonly List<SectionTerrain> Ground = new List<SectionTerrain>();
        public readonly List<StoryDoor> Doors = new List<StoryDoor>();
        public readonly List<StorySpot> Spots = new List<StorySpot>();
        public readonly List<StoryLight> Lights = new List<StoryLight>();
        public readonly List<StoryMan> Men = new List<StoryMan>();
        /// <summary>The houses a search takes (the place's `searched`), and the pairs that take them (StorySearch).</summary>
        public readonly List<StoryHouse> Searched = new List<StoryHouse>();
        public readonly List<StorySearchers> Searches = new List<StorySearchers>();
        /// <summary>The place's own sounds, that are no man's (StorySounds), and the smoke that hangs in it.</summary>
        public readonly List<StoryAir> Air = new List<StoryAir>();
        public readonly List<StorySmoke> Smoke = new List<StorySmoke>();
        /// <summary>Where it is warmer than the open night (the place's `warm`): a box and its air (C): a room over coals, a floor the fire has heated. The player's body has the air he is in.</summary>
        public readonly List<KeyValuePair<StoryBox, double>> Warm = new List<KeyValuePair<StoryBox, double>>();
        /// <summary>Where the garrison has trodden the snow so hard that no one man's print shows (the place's `trodden`: boxes; StoryPrints).</summary>
        public readonly List<StoryBox> Trodden = new List<StoryBox>();
        /// <summary>What is soft and stops nobody (quilts in a heap), but fills the picture of an eye put into it or right behind it: the camera keeps out of these as of a wall (StoryEye).</summary>
        public readonly List<StoryBox> Soft = new List<StoryBox>();
        /// <summary>Whether a foot set down at that height leaves a print there: in the snow of the open ground, and not on any floor laid over it, nor where it is trodden hard.</summary>
        public bool KeepsPrint(double x, double z, double y)
        {
            for (int i = 0; i < Trodden.Count; i++) if (Trodden[i].Holds(x, z, y + 0.9)) return false;
            double best = double.NegativeInfinity;
            string style = "snow";
            for (int i = 0; i < Ground.Count; i++)
            {
                SectionTerrain part = Ground[i];
                if (part.Kind == "wall" || part.Kind == "ceiling" || part.Kind == "field" || part.Size == null) continue;
                double dx = x - part.At[0], dz = z - part.At[1], cos = Math.Cos(part.Yaw), sin = Math.Sin(part.Yaw);
                double u = dx * cos - dz * sin, v = dx * sin + dz * cos;
                if (Math.Abs(u) > part.Size[0] / 2 || Math.Abs(v) > part.Size[1] / 2) continue;
                double top = part.Kind == "ramp" ? part.From.Value + (part.To.Value - part.From.Value) * (u / part.Size[0] + 0.5) : part.Top ?? 0;
                if (top > y + 0.2 || top < y - 0.35 || top <= best) continue;
                best = top;
                style = part.Style;
            }
            return style == "snow";
        }

        /// <summary>The place's air by the simulation's name (its climate), and whether its ground chills a man who lies on it.</summary>
        public string Climate;
        public bool GroundChill;

        /// <summary>A direction written in the story's plan, turned as its places are (StorySpace).</summary>
        public static double[] Way(double[] plan) => StorySpace.Way(plan[0], plan[1]);

        /// <summary>The files a place may be written in after its first, place.json: each holds a part of the same ground in the same form (the top of the rock), without a start.</summary>
        public static string[] Parts() => new[] { "place-top.json", "place-sea.json", "place-palace.json", "place-deep.json", "place-looks.json", "place-people.json", "place-ground.json", "place-crag.json" };

        /// <summary>The story's plan made the one its numbers are turned by (StorySpace), before any file of it is read: its place's, and its level's stops and sounds.</summary>
        public static void Plan(DataFolder content, string id) => StorySpace.Read(content, id);

        public static StoryPlace Load(DataFolder content, string id)
        {
            var parts = new List<DataNode>();
            foreach (string part in Parts()) if (content.Has("stories/" + id + "/" + part)) parts.Add(content.Parse("stories/" + id + "/" + part));
            return Of(content.Parse("stories/" + id + "/place.json"), parts.ToArray());
        }

        /// <summary>How many of the ground's solids are the first file's (the rest are the parts', in their order).</summary>
        public int OwnGround;

        public static StoryPlace Of(DataNode root, params DataNode[] parts)
        {
            if (root["kind"].Text() != "story-place") throw new FormatException(root.Path + ": kind is " + root["kind"].Text() + ", expected story-place");
            var files = new List<DataNode> { root }; files.AddRange(parts);
            StorySpace.Written(files.ToArray());
            var place = new StoryPlace { Id = root["id"].Text(), Sea = root.Has("sea") ? root["sea"].Number() : (double?)null, StartAt = Numbers(root["start"]["at"]), StartFacing = root["start"].Has("facing") ? root["start"]["facing"].Number() : 0 };
            Read(place, root);
            place.OwnGround = place.Ground.Count;
            foreach (DataNode part in parts)
            {
                if (part["kind"].Text() != "story-place" || part["id"].Text() != place.Id) throw new FormatException(part.Path + ": not a part of the place " + place.Id);
                Read(place, part);
            }
            place.Turn();
            return place;
        }

        // One file's lists, added to the place's.
        private static void Read(StoryPlace place, DataNode root)
        {
            if (root.Has("areas")) foreach (KeyValuePair<string, DataNode> region in root["areas"].Members)
            {
                var boxes = new List<StoryBox>();
                if (region.Value.IsArray) for (int i = 0; i < region.Value.Count; i++) boxes.Add(StoryBox.Of(region.Value[i]));
                else boxes.Add(StoryBox.Of(region.Value));
                place.Regions[region.Key] = boxes;
            }
            if (root.Has("noise")) for (int i = 0; i < root["noise"].Count; i++) place.Noise.Add(StoryBox.Of(root["noise"][i]));
            if (root.Has("water"))
            {
                DataNode w = root["water"];
                // (one part has the sea's levels; another may let the same sea into boxes and past ledges of its own)
                if (w.Has("levels"))
                {
                    place.Water = new StoryWater { Rise = w["rise"].Number(), Lost = w["lost"].Number() };
                    foreach (KeyValuePair<string, DataNode> level in w["levels"].Members) place.Water.Levels[level.Key] = level.Value.Number();
                }
                else if (place.Water == null) throw new FormatException(w.Path + ": the sea's levels are in no part before this one");
                for (int i = 0; i < w["boxes"].Count; i++) place.Water.Boxes.Add(StoryBox.Of(w["boxes"][i]));
                if (w.Has("ebb"))
                {
                    if (w["ebb"].Has("after")) { place.Water.After = w["ebb"]["after"].Number(); place.Water.Fall = w["ebb"]["fall"].Number(); }
                    for (int i = 0; i < w["ebb"]["ledges"].Count; i++) place.Water.Ledges.Add(StoryBox.Of(w["ebb"]["ledges"][i]));
                }
            }
            if (root.Has("bell")) place.Hung = Numbers(root["bell"]);
            if (root.Has("pools")) for (int i = 0; i < root["pools"].Count; i++) place.Pools.Add(StoryBox.Of(root["pools"][i]));
            if (root.Has("covered")) for (int i = 0; i < root["covered"].Count; i++) place.Covered.Add(StoryBox.Of(root["covered"][i]));
            if (root.Has("ground")) for (int i = 0; i < root["ground"].Count; i++)
            {
                place.Ground.Add(Solid(root["ground"][i]));
                place.Stones.Add(root["ground"][i].Has("stone") ? root["ground"][i]["stone"].Text() : null);
            }
            if (root.Has("doors"))
                for (int i = 0; i < root["doors"].Count; i++)
                {
                    DataNode d = root["doors"][i];
                    place.Doors.Add(new StoryDoor { Link = d["link"].Text(), Gate = d.Has("gate") ? d["gate"].Text() : "door." + d["link"].Text(), At = Numbers(d["at"]), Size = Numbers(d["size"]), Yaw = d.Has("yaw") ? d["yaw"].Number() : 0, Stone = d.Has("stone") ? d["stone"].Text() : null, Bottom = d.Has("bottom") ? d["bottom"].Number() : 0, Top = d["top"].Number() });
                }
            if (root.Has("spots"))
                for (int i = 0; i < root["spots"].Count; i++)
                {
                    DataNode s = root["spots"][i];
                    var spot = new StorySpot { Kind = s["kind"].Text(), Id = s["id"].Text(), Area = s.Has("area") ? s["area"].Text() : null, At = Numbers(s["at"]) };
                    if (s.Has("y")) spot.Y = s["y"].Number();
                    if (spot.Kind == "rest") spot.Reach = 2.4;   // (a fire is sat down by, not stood in)
                    if (s.Has("reach")) spot.Reach = s["reach"].Number();
                    if (s.Has("loud")) spot.Loud = s["loud"].Number();
                    if (s.Has("rings")) spot.Rings = Numbers(s["rings"]);
                    place.Spots.Add(spot);
                }
            if (root.Has("lights"))
                for (int i = 0; i < root["lights"].Count; i++)
                    place.Lights.Add(new StoryLight { At = Numbers(root["lights"][i]["at"]), Reach = root["lights"][i]["reach"].Number(), Lit = root["lights"][i]["lit"].Number(),
                        Y = root["lights"][i].Has("y") ? root["lights"][i]["y"].Number() : (double?)null, High = root["lights"][i].Has("high") ? root["lights"][i]["high"].Number() : (double?)null, Show = root["lights"][i].Has("show") ? root["lights"][i]["show"].Text() : null });
            if (root.Has("climate")) place.Climate = root["climate"].Text();
            if (root.Has("ground_chill")) place.GroundChill = root["ground_chill"].Bool();
            if (root.Has("searched")) for (int i = 0; i < root["searched"].Count; i++) place.Searched.Add(StoryHouse.Of(root["searched"][i]));
            if (root.Has("searches")) for (int i = 0; i < root["searches"].Count; i++) place.Searches.Add(StorySearchers.Of(root["searches"][i]));
            if (root.Has("sounds")) for (int i = 0; i < root["sounds"].Count; i++) place.Air.Add(StoryAir.Of(root["sounds"][i]));
            if (root.Has("opening")) place.Opening = StoryOpening.Of(root["opening"]);
            if (root.Has("start") && root["start"].Has("low")) place.StartLow = root["start"]["low"].Bool();
            if (root.Has("warm")) for (int i = 0; i < root["warm"].Count; i++) place.Warm.Add(new KeyValuePair<StoryBox, double>(Box(root["warm"][i]), root["warm"][i]["air"].Number()));
            if (root.Has("trodden")) for (int i = 0; i < root["trodden"].Count; i++) place.Trodden.Add(Box(root["trodden"][i]));
            if (root.Has("soft")) for (int i = 0; i < root["soft"].Count; i++) place.Soft.Add(Box(root["soft"][i]));
            if (root.Has("smoke")) for (int i = 0; i < root["smoke"].Count; i++) place.Smoke.Add(StorySmoke.Of(root["smoke"][i]));
            if (root.Has("men"))
                for (int i = 0; i < root["men"].Count; i++)
                {
                    DataNode m = root["men"][i];
                    var man = new StoryMan { Id = m["id"].Text(), Area = m.Has("area") ? m["area"].Text() : null, Preset = m["preset"].Text(), Post = Numbers(m["post"]), Facing = m.Has("facing") ? m["facing"].Number() : 0 };
                    if (m.Has("kind")) man.Kind = m["kind"].Text();
                    if (m.Has("outfit")) { man.Outfit = m["outfit"][0].Text(); man.Design = (int)m["outfit"][1].Number(); }
                    if (m.Has("style")) man.Style = m["style"].Text();
                    if (m.Has("lies")) man.LiesDead = m["lies"].Text() == "dead";
                    if (m.Has("goes"))
                    {
                        DataNode g = m["goes"];
                        man.Goes = new StoryGoes { When = g["when"].Text(), Area = g["area"].Text(), Post = Numbers(g["post"]), Stood = man.Post, StoodIn = man.Area, After = g["after"].Number() };
                        for (int k = 0; k < g["way"].Count; k++) man.Goes.Way.Add(Numbers(g["way"][k]));
                    }
                    if (m.Has("work")) man.Work = StoryWork.Of(m["work"]);
                    if (m.Has("sleeps")) man.Sleeps = m["sleeps"].Bool();
                    if (m.Has("tracks")) man.Tracks = m["tracks"].Number();
                    if (m.Has("reads")) man.Reads = m["reads"].Number();
                    if (m.Has("warms")) man.Warms = m["warms"].Number();
                    if (m.Has("coughs")) man.Coughs = Numbers(m["coughs"]);
                    if (m.Has("name")) man.Name = m["name"].Text();
                    if (m.Has("freed")) { man.Freed = m["freed"]["outfit"][0].Text(); man.FreedDesign = (int)m["freed"]["outfit"][1].Number(); man.FreedName = m["freed"].Has("name") ? m["freed"]["name"].Text() : null; }
                    if (m.Has("hours"))
                    {
                        // (the first is his own post, at every bell no other names)
                        man.Hours = new List<StoryHour> { new StoryHour { Area = man.Area, Post = man.Post, Facing = man.Facing } };
                        for (int k = 0; k < m["hours"].Count; k++)
                        {
                            DataNode h = m["hours"][k];
                            var hour = new StoryHour { Area = h.Has("area") ? h["area"].Text() : man.Area, Post = Numbers(h["post"]), Facing = h.Has("facing") ? h["facing"].Number() : 0 };
                            for (int b = 0; b < h["bells"].Count; b++) hour.Bells.Add(h["bells"][b].Int());
                            man.Hours.Add(hour);
                        }
                    }
                    // (a lantern: [reach, lit], or true for the watch's usual one)
                    if (m.Has("lantern")) man.Lantern = m["lantern"].IsBool ? (m["lantern"].Bool() ? new[] { 7, 0.8 } : null) : Numbers(m["lantern"]);
                    if (m.Has("patrol"))
                    {
                        man.Patrol = new List<double[]>();
                        for (int k = 0; k < m["patrol"].Count; k++) man.Patrol.Add(Numbers(m["patrol"][k]));
                    }
                    place.Men.Add(man);
                }
        }

        /// <summary>The file is the picture's plan ([east, north], facings counter-clockwise from east): turned here, once, into the simulation's space.</summary>
        private string _stamp;

        /// <summary>What the place is made of, in a word: its men in their order, its ground and its doors. A save of a world made of another is not loaded as it stands.</summary>
        public string Stamp
        {
            get
            {
                if (_stamp != null) return _stamp;
                ulong hash = 14695981039346656037;
                void Add(string text) { unchecked { foreach (char c in text ?? "-") { hash ^= c; hash *= 1099511628211; } hash ^= 31; hash *= 1099511628211; } }
                void Number(double? value) => Add(value == null ? null : value.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                foreach (StoryMan man in Men) { Add(man.Id); Add(man.Preset); Add(man.Kind); Add(man.Outfit); if (man.Goes != null) { Add(man.Goes.When); foreach (double v in man.Goes.Post) Number(v); } }
                foreach (SectionTerrain solid in Ground)
                {
                    Add(solid.Kind);
                    if (solid.At != null) foreach (double v in solid.At) Number(v);
                    if (solid.Size != null) foreach (double v in solid.Size) Number(v);
                    Number(solid.Top); Number(solid.Bottom); Number(solid.From); Number(solid.To);
                }
                foreach (StoryDoor door in Doors) { Add(door.Gate); foreach (double v in door.At) Number(v); Number(door.Bottom); Number(door.Top); }
                return _stamp = hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        private void Turn()
        {
            double[] start = StorySpace.Ground(StartAt[0], StartAt[2]);
            StartAt = new[] { start[0], StartAt[1], start[1] };
            StartFacing = StorySpace.Yaw(StartFacing);
            foreach (KeyValuePair<string, List<StoryBox>> region in Regions)
                for (int i = 0; i < region.Value.Count; i++) region.Value[i].At = StorySpace.Ground(region.Value[i].At[0], region.Value[i].At[1]);
            for (int i = 0; i < Noise.Count; i++) Noise[i].At = StorySpace.Ground(Noise[i].At[0], Noise[i].At[1]);
            if (Water != null) foreach (List<StoryBox> boxes in new[] { Water.Boxes, Water.Ledges }) for (int i = 0; i < boxes.Count; i++) boxes[i].At = StorySpace.Ground(boxes[i].At[0], boxes[i].At[1]);
            if (Hung != null) { double[] hangs = StorySpace.Ground(Hung[0], Hung[2]); Hung = new[] { hangs[0], Hung[1], hangs[1] }; }
            for (int i = 0; i < Pools.Count; i++) Pools[i].At = StorySpace.Ground(Pools[i].At[0], Pools[i].At[1]);
            for (int i = 0; i < Covered.Count; i++) Covered[i].At = StorySpace.Ground(Covered[i].At[0], Covered[i].At[1]);
            for (int i = 0; i < Ground.Count; i++)
            {
                Ground[i].At = StorySpace.Ground(Ground[i].At[0], Ground[i].At[1]);
                Ground[i].Yaw = StorySpace.Yaw(Ground[i].Yaw);
                if (Ground[i].Heights != null) Ground[i].Heights = StorySpace.Heights(Ground[i].Heights, (int)Ground[i].Cells[0] + 1);
            }
            for (int i = 0; i < Doors.Count; i++)
            {
                Doors[i].At = StorySpace.Ground(Doors[i].At[0], Doors[i].At[1]);
                Doors[i].Yaw = StorySpace.Yaw(Doors[i].Yaw);
            }
            for (int i = 0; i < Spots.Count; i++)
            {
                Spots[i].At = StorySpace.Ground(Spots[i].At[0], Spots[i].At[1]);
                if (Spots[i].Rings == null) continue;
                double[] rings = StorySpace.Ground(Spots[i].Rings[0], Spots[i].Rings[1]);
                Spots[i].Rings[0] = rings[0];
                Spots[i].Rings[1] = rings[1];
            }
            for (int i = 0; i < Lights.Count; i++) Lights[i].At = StorySpace.Ground(Lights[i].At[0], Lights[i].At[1]);
            for (int i = 0; i < Men.Count; i++)
            {
                double[] post = StorySpace.Ground(Men[i].Post[0], Men[i].Post[2]);
                Men[i].Post = new[] { post[0], Men[i].Post[1], post[1] };
                Men[i].Facing = StorySpace.Yaw(Men[i].Facing);
                if (Men[i].Hours != null)
                    foreach (StoryHour hour in Men[i].Hours)
                    {
                        double[] there = StorySpace.Ground(hour.Post[0], hour.Post[2]);
                        hour.Post = new[] { there[0], hour.Post[1], there[1] };
                        hour.Facing = StorySpace.Yaw(hour.Facing);
                    }
                if (Men[i].Goes != null)
                {
                    StoryGoes goes = Men[i].Goes;
                    goes.Stood = (double[])Men[i].Post.Clone();
                    double[] there = StorySpace.Ground(goes.Post[0], goes.Post[2]);
                    goes.Post = new[] { there[0], goes.Post[1], there[1] };
                    for (int k = 0; k < goes.Way.Count; k++) goes.Way[k] = StorySpace.Ground(goes.Way[k][0], goes.Way[k][1]);
                }
                if (Men[i].Patrol != null) for (int k = 0; k < Men[i].Patrol.Count; k++) Men[i].Patrol[k] = StorySpace.Ground(Men[i].Patrol[k][0], Men[i].Patrol[k][1]);
            }
        }

        public static double[] Numbers(DataNode list)
        {
            var numbers = new double[list.Count];
            for (int i = 0; i < numbers.Length; i++) numbers[i] = list[i].Number();
            return numbers;
        }

        private static SectionTerrain Solid(DataNode s)
        {
            var solid = new SectionTerrain { Kind = s["kind"].Text(), At = Numbers(s["at"]), Size = Numbers(s["size"]), Yaw = s.Has("yaw") ? s["yaw"].Number() : 0 };
            if (s.Has("top")) solid.Top = s["top"].Number();
            if (s.Has("bottom")) solid.Bottom = s["bottom"].Number();
            if (s.Has("id")) solid.Id = s["id"].Text();
            if (s.Has("steps")) solid.Steps = s["steps"].Number();
            if (s.Has("from")) solid.From = s["from"].Number();
            if (s.Has("rise")) solid.Rise = s["rise"].Number();
            if (s.Has("to")) solid.To = s["to"].Number();
            if (s.Has("style")) solid.Style = Underfoot(s["style"].Text());
            // (a piece of land: a grid of heights, as the baked places have it)
            if (s.Has("cells")) { solid.Cells = Numbers(s["cells"]); solid.Heights = Numbers(s["heights"]); }
            return solid;
        }

        /// <summary>The area a point is in (the first whose boxes hold it, in the file's order); null outside them all.</summary>
        public string AreaAt(double x, double z, double y)
        {
            foreach (KeyValuePair<string, List<StoryBox>> region in Regions)
                for (int i = 0; i < region.Value.Count; i++) if (region.Value[i].Holds(x, z, y)) return region.Key;
            return null;
        }

        /// <summary>The light at a point: the area's own, lifted by the lights that reach it (each falls off to nothing at its reach).</summary>
        /// <summary>Whether a point is under cover (the rain does not reach it).</summary>
        /// <summary>The ground under a foot there, as it sounds: the last box of the place's noise that holds the point (a later one lies on an earlier); null for plain ground.</summary>
        public StoryBox NoiseAt(double x, double z, double y)
        {
            for (int i = Noise.Count - 1; i >= 0; i--) if (Noise[i].Holds(x, z, y)) return Noise[i];
            return null;
        }

        public bool CoveredAt(double x, double z, double y)
        {
            for (int i = 0; i < Covered.Count; i++) if (Covered[i].Holds(x, z, y)) return true;
            return false;
        }

        /// <summary>The light at a point: the area's own, and the place's lights by how near they are. `reaches`: how much of each comes there past the walls (0 to 1), asked only for a light that would count; null: all.</summary>
        public double LitAt(StoryLevel level, double x, double z, double y, Func<StoryLight, double> reaches = null)
        {
            string area = AreaAt(x, z, y);
            double lit = area != null && level.HasArea(area) ? level.Area(area).Lit : 0;
            for (int i = 0; i < Lights.Count; i++)
            {
                StoryLight light = Lights[i];
                double apart = Math.Sqrt((x - light.At[0]) * (x - light.At[0]) + (z - light.At[1]) * (z - light.At[1]));
                if (light.Y.HasValue && Math.Abs(y - light.Y.Value) > 3) continue;
                double cast = light.Lit * (1 - apart / light.Reach);
                if (apart < light.Reach && cast > lit) lit = Math.Max(lit, cast * (reaches?.Invoke(light) ?? 1));
            }
            return lit;
        }

        /// <summary>The faults of the place against its level, each a sentence.</summary>
        public List<string> Check(StoryLevel level)
        {
            var faults = new List<string>();
            foreach (KeyValuePair<string, List<StoryBox>> region in Regions) if (!level.HasArea(region.Key)) faults.Add("the region " + region.Key + " is no area of " + level.Id);
            for (int i = 0; i < Doors.Count; i++) if (level.Links.FindIndex(l => l.Key == Doors[i].Link) < 0) faults.Add("the door " + Doors[i].Link + " is no link of " + level.Id);
            for (int i = 0; i < Men.Count; i++) if (Men.FindIndex(m => m.Id == Men[i].Id) != i) faults.Add("two men are " + Men[i].Id);
            foreach (StorySearchers pair in Searches)
            {
                foreach (string man in pair.Men) if (Men.FindIndex(m => m.Id == man) < 0) faults.Add("the search " + pair.Id + " names " + man + ", no man");
                if (pair.Men.Count == 0 || pair.Courses.Count == 0) faults.Add("the search " + pair.Id + " has no men or no course");
                foreach (DataNode course in pair.Courses)
                    for (int i = 0; i < course.Count; i++) if (course[i].IsString && Searched.FindIndex(h => h.Id == course[i].Text()) < 0) faults.Add("the search " + pair.Id + " takes " + course[i].Text() + ", no house");
            }
            if (Water != null) foreach (string tide in level.Tides) if (!Water.Levels.ContainsKey(tide)) faults.Add("the water has no level for the tide " + tide);
            if (Men.Count > level.Settings.MenMost) faults.Add(Men.Count + " men, more than the level's " + level.Settings.MenMost);
            if (AreaAt(StartAt[0], StartAt[2], StartAt[1]) != level.Settings.Start) faults.Add("the start stands in " + (AreaAt(StartAt[0], StartAt[2], StartAt[1]) ?? "no area") + ", not in " + level.Settings.Start);
            return faults;
        }

        /// <summary>
        /// The stage's definition: one section holding the whole place (its ground, its doors as gates, its men as spawns). Each call makes a new
        /// one. A door's gate is one wall while closed and nothing while open.
        /// </summary>
        public Def ToDef()
        {
            double minX = double.PositiveInfinity, maxX = double.NegativeInfinity, minZ = double.PositiveInfinity, maxZ = double.NegativeInfinity;
            for (int i = 0; i < Ground.Count; i++)
            {
                double reach = Math.Max(Ground[i].Size[0], Ground[i].Size[1]) / 2;
                minX = Math.Min(minX, Ground[i].At[0] - reach); maxX = Math.Max(maxX, Ground[i].At[0] + reach);
                minZ = Math.Min(minZ, Ground[i].At[1] - reach); maxZ = Math.Max(maxZ, Ground[i].At[1] + reach);
            }
            var section = new Section
            {
                Id = Id, Name = Id,
                Bounds = JsValue.OfObject(new Bounds { At = new[] { (minX + maxX) / 2, (minZ + maxZ) / 2 }, Size = new[] { maxX - minX + 4, maxZ - minZ + 4 } }),
                Terrain = new List<SectionTerrain>(Ground), Portals = new List<Portal>(), Spawns = new List<LevelSpawnDef>(), Gates = new List<Gate>(),
            };
            for (int i = 0; i < Doors.Count; i++)
            {
                StoryDoor door = Doors[i];
                var leaf = new Closed { Kind = "wall", At = door.At, Size = door.Size, Yaw = door.Yaw, Bottom = door.Bottom, Top = door.Top, Id = door.Gate };
                section.Gates.Add(new Gate { Id = door.Gate, At = new[] { door.At[0], door.Bottom, door.At[1] }, State = "closed", States = new States { Closed = new List<Closed> { leaf }, Open = new List<JsValue>() } });
            }
            for (int i = 0; i < Men.Count; i++)
            {
                StoryMan man = Men[i];
                var spawn = new LevelSpawnDef { Id = man.Id, Preset = man.Outfit != null || man.Style != null || man.Name != null ? StoryCast.Own + man.Id : man.Preset, Role = man.Grey ? "civilian" : "enemy", Post = man.Post, Facing = man.Facing };
                if (man.Patrol != null) spawn.Patrol = man.Patrol;
                section.Spawns.Add(spawn);
            }
            var def = new Def { Id = Id, Title = Id, Start = new Start { Section = Id, At = StartAt, Facing = StartFacing }, Sections = new List<Section> { section } };
            if (Water != null) def.Sea = Water.Lost;
            else if (Sea.HasValue) def.Sea = Sea;
            if (Climate != null) def.Climate = Climate;
            if (GroundChill) def.GroundChill = true;
            return def;
        }
    }
}
