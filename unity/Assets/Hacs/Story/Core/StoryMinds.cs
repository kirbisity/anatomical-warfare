// Who has noticed whom: a first cut of awareness for the story, as minds over the simulation, with no new physics. A man sees by light and
// distance (and by where he faces, and only with a clear line: the terrain's own ray); he hears by noise (the player's pace and the weight
// of his harness, less through a wall); a man who has seen tells those in earshot, who go to look; a man who finds nothing searches a while,
// calms down and walks back to his post. A man who has seen is given to the fight AI (he is no longer `driven`); every other is stood,
// walked and turned from here. The web's awareness.js is the reference for the shape (its states, its cone, its near sense), not the spec.
// Three rules of the level sit on top, each a row of the level's `minds` data:
//   the coat: in it, at a walk, unlit and with steel put up, a man passes for one of the garrison until he is close under a light;
//   the bowl: the one in the locked iron does not rise for a bareheaded man with the bowl and no steel in his hand;
//   the locked helmet: who wears one (the gear's own headLocked) sees through its slit, a narrow cone and a short way, and tells nobody.
// How the player carries himself is read from the simulation where it knows (his pace, a lit torch, his helmet) and from the facts' marks
// where it does not yet ("steel_up": the simulation has no sheath).
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Story
{
    /// <summary>The minds' tuning; every value may be set in the level's file (`minds`).</summary>
    /// <summary>A step of the watch that the player hears: whose, where, how near to full (1 at his ear, 0 at the edge of hearing), how far it is heard from where he stands (m; half through a wall), and the ground's name (null: plain).</summary>
    public sealed class StoryStep
    {
        public string Id;
        /// <summary>The man's id in the world (the sound log's `who`).</summary>
        public int Fighter;
        public double X, Z, Near, Reach;
        /// <summary>How high his foot stands: over the player's head where he goes above him.</summary>
        public double Y;
        public string Ground;
    }

    public sealed class StoryMindsConfig
    {
        /// <summary>Seconds between a man's looks.</summary>
        public double Every = 0.25;
        /// <summary>How far a man sees in full light (m), and the full angle he sees in (degrees) at his post.</summary>
        public double Range = 24, Cone = 140;
        /// <summary>Within this (m) he makes out whoever is before him in any light. Behind him he has his ears alone: a step that carries to him, or a man so close that he feels him (`Touch`).</summary>
        public double Near = 2.5, Touch = 0.55;
        /// <summary>A helmet of so much (kg) and more is iron on the head; a bonnet is not.</summary>
        public const double Iron = 0.4;
        /// <summary>The light under which nothing is made out beyond `Near`.</summary>
        public double Dark = 0.05;
        /// <summary>A carried light shows a man from this many times as far.</summary>
        public double LightFar = 1.5;
        /// <summary>
        /// Glare (minds.glare, 0: none): a man who stands in more light than the one he looks for sees that much less far into the dark, the share lost for each
        /// 1 of light between them. The men at a brazier are half blind beyond it, and so is the one who carries the lantern.
        /// </summary>
        public double Glare;
        /// <summary>The share of a deed's noise left when it is done slowly (minds.slow_deed): the quiet step held, the player in his walk, not on guard, or crawling.</summary>
        public double SlowDeed = 0.35;
        /// <summary>The full angle of a man searching.</summary>
        public double SearchCone = 220;
        /// <summary>How far a walk and a run are heard (m), the speed (m/s) from which it is a run, and the speed under which he is still.</summary>
        public double Walk = 5, Run = 15, RunSpeed = 2.6, Still = 0.25;
        /// <summary>
        /// How a slower step is quieter than its pace (minds.soft): a walk's reach is the share of a full walk's pace (1.4 m/s) to this power. 1.6: the quiet
        /// step, half a walk's pace (the held key, the stick pushed half way), is heard a third as far as a walk.
        /// </summary>
        public double Soft = 1.6;
        /// <summary>The same power for whoever does not mean to be quiet (minds.tread): the watch on its round, whose feet at half a walk's pace are still three quarters as loud.</summary>
        public double Tread = 0.45;
        /// <summary>
        /// The storm in the watch's rules, both 0 (none) unless the level asks (minds.flash, minds.thunder). Flash: the light a stroke of lightning throws on a man under
        /// the open sky at its brightest (1: as a lamp at his feet), for as long as it lasts and no longer. Thunder: the share of a step's and a deed's reach that the
        /// storm at its loudest covers (0.7: three tenths are left), by how loud it is now. Nothing tells the player; who waits for the thunder is not heard.
        /// </summary>
        public double Flash, Thunder;
        /// <summary>A harness of `HarnessFull` kg and more is heard `1 + HarnessGain` times as far.</summary>
        public double HarnessGain = 0.6, HarnessFull = 25;
        /// <summary>His harness taken in kg against HarnessFull. False, for a place tuned without it: the bare share of his weight (about 0.3), as it was first written, so that no harness is heard.</summary>
        public bool WeighsKit;
        /// <summary>
        /// How far the plates of a man in `HarnessFull` kg are heard at a brisk walk (1.4 m/s) in the open of this night (m; `plates`), beside his feet; 0: his harness makes his step carry further
        /// and no more (HarnessGain). They clatter however softly he treads: the sound goes with the root of their weight and with his speed, and twice as loud is twice as far. An estimate: laced plates
        /// at a walk about 58 dB a metre off, a still winter's night 28, thirty decibels between them.
        /// </summary>
        public double Plates;
        /// <summary>The share of a step's reach that rain leaves (the level's one number, minds.rain_hush; 1: rain covers nothing).</summary>
        public double RainHush = 0.7;
        /// <summary>The same under a roof, where the rain beats down less (minds.roof_hush).</summary>
        public double RoofHush = 0.9;
        /// <summary>
        /// The surf (minds.surf: low, high, hush): at `SurfLow` m above the sea and under, only `SurfHush` of a step's reach is left (1: no surf; Dunnottar's 0.35: on the strand one hears
        /// nothing else); it wears off with height to nothing at `SurfHigh` m (on the top of the rock steps are heard).
        /// </summary>
        public double SurfLow = 5, SurfHigh = 40, SurfHush = 1;
        /// <summary>How many times as far as on plain ground a step to the knee in the sea is heard.</summary>
        public double Splash = 1.6;
        /// <summary>The share of a sound that comes through a wall.</summary>
        public double ThroughWall = 0.5;
        /// <summary>The share of a step that comes through a door or a gate, where the two stand either side of one (minds.through_door; absent: a wall's share, as it was). Planks and a yett's bars are no masonry to the ear.</summary>
        public double? ThroughDoor;
        /// <summary>The share of a noise's reach that wakes a sleeper.</summary>
        public double SleepHears = 0.4;
        /// <summary>A woken man: how long he lies listening before he moves, how much longer than in a fight each stage of his getting up takes, and how long he looks toward the noise once he stands.</summary>
        public double WakeLies = 1.2, WakeSlow = 1.8, WakeLooks = 2.5;
        /// <summary>How far a shout carries (m).</summary>
        public double Earshot = 18;
        /// <summary>Seconds a man who has lost his man goes on before he searches; seconds he searches before he calms down.</summary>
        public double Lose = 4, Search = 20;
        /// <summary>Paces: a patrol's, a search's and a walk home's (shares of a full walk).</summary>
        public double PatrolPace = 0.5, SearchPace = 1, HomePace = 0.6;
        /// <summary>The coat: the item, how close (m) and under what light it is seen through.</summary>
        public string CoatItem = "coat";
        public double CoatClose = 3, CoatLit = 0.5;
        /// <summary>The bowl: the item the one in the iron does not rise for.</summary>
        public string BowlItem = "bowl";
        /// <summary>The locked helmet: its cone (degrees) and how far it sees (m).</summary>
        public double HelmetCone = 50, HelmetRange = 7;
        /// <summary>The fact that ends his watch (he is freed).</summary>
        public string FreedFlag = "";
        /// <summary>
        /// Sight by how the player carries himself (minds.stance, m: run, walk, still, crawl): how far a man facing him makes him out in the dark; light on him lifts it toward
        /// `Range`. Null: by light alone.
        /// </summary>
        public double[] Stance;
        /// <summary>A man who has seen him runs him down (minds.chase): at his own body's run while he sees him further off than his weapon reaches, and pays for it in breath.</summary>
        public bool Chase;
        /// <summary>Who has lost him from sight knows no more than where he last saw or heard him: he runs there, looks about, and searches from there; and he has eyes before him only, also in the chase. False: for `lose`
        /// seconds he follows where the player really is, and sees all round, as the fight's own wits have it.</summary>
        public bool LosesBySight;
        /// <summary>Where the wind comes from, in the plan's own steps (`lee`: [east, second]): close under a wall on that side the snow keeps no print (StoryPrints.Lee). Null: everywhere.</summary>
        public double[] Lee;
        /// <summary>What a second of the chase costs him of his breath, under what he stops running and from what he runs again.</summary>
        public double ChaseBreath = 0.02, ChaseSpent = 0.12, ChaseRested = 0.4;
        /// <summary>No light goes through a wall, a carried one or the place's own (minds.lamp_walls; false: as it was once).</summary>
        public bool LampWalls = true;
        /// <summary>How far the talk of a search is heard (m), and its rummaging.</summary>
        public double Talk = 18, Rummage = 12;
        /// <summary>How far a man's cough carries (m); 0: as his talk.</summary>
        public double Cough;
        /// <summary>Sound through a wall by what the wall is of and how thick (StoryEar), for the player's ears and the watch's; false: the one share (ThroughWall) for every wall.</summary>
        public bool WallsByStuff;
        /// <summary>The most any walls take of a sound (dB, with WallsByStuff): it comes in by whatever stands open. 30: a house of stone, shut; about 15: one with a window ajar.</summary>
        public double WallsMost = 30;
        /// <summary>How many times as far a man hears who stands and listens (minds.listens).</summary>
        public double Listens = 1.7;
        /// <summary>The player's breath is heard, and he can hold it (minds.breath; StoryBreath).</summary>
        public bool Breath;
        /// <summary>
        /// Who comes upon him all at once, within two steps, on a round or an errand and with nobody told of him, is as startled as he is (minds.startle, s; 0: not): he cries out, stands so long, and only
        /// then acts. The start itself is over in a fifth of a second; to know what it is and to have his hand at his weapon takes a man about a second (an estimate).
        /// </summary>
        public double Startle;
        /// <summary>Within how far of him that is (m): two steps.</summary>
        public const double StartleWithin = 2;
        /// <summary>He screams as he runs from who has seen him (minds.screams; StoryScream).</summary>
        public bool Screams;

        public static StoryMindsConfig Of(DataNode node)
        {
            var c = new StoryMindsConfig();
            if (node == null) return c;
            foreach (KeyValuePair<string, DataNode> row in node.Members)
            {
                switch (row.Key)
                {
                    case "every": c.Every = row.Value.Number(); break;
                    case "range": c.Range = row.Value.Number(); break;
                    case "rain_hush": c.RainHush = row.Value.Number(); break;
                    case "roof_hush": c.RoofHush = row.Value.Number(); break;
                    case "surf": c.SurfLow = row.Value["low"].Number(); c.SurfHigh = row.Value["high"].Number(); c.SurfHush = row.Value["hush"].Number(); break;
                    case "stance": c.Stance = new[] { row.Value["run"].Number(), row.Value["walk"].Number(), row.Value["still"].Number(), row.Value["crawl"].Number() }; break;
                    case "chase": c.Chase = row.Value.Bool(); break;
                    case "loses_by_sight": c.LosesBySight = row.Value.Bool(); break;
                    case "lee": c.Lee = StoryPlace.Numbers(row.Value); break;
                    case "chase_breath": c.ChaseBreath = row.Value.Number(); break;
                    case "lamp_walls": c.LampWalls = row.Value.Bool(); break;
                    case "listens": c.Listens = row.Value.Number(); break;
                    case "breath": c.Breath = row.Value.Bool(); break;
                    case "startle": c.Startle = row.Value.Number(); break;
                    case "screams": c.Screams = row.Value.Bool(); break;
                    case "talk": c.Talk = row.Value.Number(); break;
                    case "cough": c.Cough = row.Value.Number(); break;
                    case "walls_most": c.WallsMost = row.Value.Number(); break;
                    case "walls_by_stuff": c.WallsByStuff = row.Value.Bool(); break;
                    case "rummage": c.Rummage = row.Value.Number(); break;
                    case "sleep_hears": c.SleepHears = row.Value.Number(); break;
                    case "wake_lies": c.WakeLies = row.Value.Number(); break;
                    case "wake_slow": c.WakeSlow = row.Value.Number(); break;
                    case "wake_looks": c.WakeLooks = row.Value.Number(); break;
                    case "splash": c.Splash = row.Value.Number(); break;
                    case "cone": c.Cone = row.Value.Number(); break;
                    case "near": c.Near = row.Value.Number(); break;
                    case "dark": c.Dark = row.Value.Number(); break;
                    case "light_far": c.LightFar = row.Value.Number(); break;
                    case "glare": c.Glare = row.Value.Number(); break;
                    case "slow_deed": c.SlowDeed = row.Value.Number(); break;
                    case "soft": c.Soft = row.Value.Number(); break;
                    case "tread": c.Tread = row.Value.Number(); break;
                    case "flash": c.Flash = row.Value.Number(); break;
                    case "thunder": c.Thunder = row.Value.Number(); break;
                    case "search_cone": c.SearchCone = row.Value.Number(); break;
                    case "walk": c.Walk = row.Value.Number(); break;
                    case "run": c.Run = row.Value.Number(); break;
                    case "run_speed": c.RunSpeed = row.Value.Number(); break;
                    case "still": c.Still = row.Value.Number(); break;
                    case "harness_gain": c.HarnessGain = row.Value.Number(); break;
                    case "plates": c.Plates = row.Value.Number(); break;
                    case "weighs_kit": c.WeighsKit = row.Value.Bool(); break;
                    case "harness_full": c.HarnessFull = row.Value.Number(); break;
                    case "through_wall": c.ThroughWall = row.Value.Number(); break;
                    case "through_door": c.ThroughDoor = row.Value.Number(); break;
                    case "earshot": c.Earshot = row.Value.Number(); break;
                    case "lose": c.Lose = row.Value.Number(); break;
                    case "search": c.Search = row.Value.Number(); break;
                    case "patrol_pace": c.PatrolPace = row.Value.Number(); break;
                    case "search_pace": c.SearchPace = row.Value.Number(); break;
                    case "home_pace": c.HomePace = row.Value.Number(); break;
                    case "coat": c.CoatItem = row.Value["item"].Text(); c.CoatClose = row.Value["close"].Number(); c.CoatLit = row.Value["lit"].Number(); break;
                    case "bowl": c.BowlItem = row.Value["item"].Text(); break;
                    case "helmet": c.HelmetCone = row.Value["cone"].Number(); c.HelmetRange = row.Value["range"].Number(); c.FreedFlag = row.Value.Has("freed") ? row.Value["freed"].Text() : c.FreedFlag; break;
                    default: throw new FormatException(row.Value.Path + ": the minds have no such value");
                }
            }
            return c;
        }
    }

    /// <summary>One man's mind. `State`: "post", "patrol", "sleep" (off watch: a noise near by, a shout or a blow wakes him), "alert" (he has seen: the fight AI has him), "search", "return", "free", "dead".</summary>
    public sealed class StoryMind
    {
        public string Id;
        public int Fighter;
        public string Kind;
        public string State = "post";
        public double Since;
        public double[] Post;
        public double Facing;
        public List<double[]> Patrol;
        /// <summary>The lantern he carries, [reach, lit]; null: none.</summary>
        public double[] Lantern;
        public int Leg;
        internal double Warms, WarmTill;   // (0: when he first sets out he has been there long enough)
        /// <summary>Since when he has been beside the point of his round he walks to (s); NaN: he is not.</summary>
        internal double Beside = double.NaN;
        internal double Called = double.NegativeInfinity;
        /// <summary>He has a cry to give and could not yet (NeckHold.CanCry); how often he has cried out; and when he was last heard kicking in another's hold.</summary>
        internal bool Owes;
        public int Cries;
        internal double KickHeard = double.NegativeInfinity;
        /// <summary>Out or senseless, he has been found by one of his own (or lay there from the beginning): he rouses nobody more.</summary>
        public bool Found;
        /// <summary>The light his eyes are set for now (0 to 1; NaN: not looked at yet), and when that was reckoned.</summary>
        public double Eyes = double.NaN;
        internal double EyesAt;
        /// <summary>He has come upon the player and stands startled until then (s; NaN: not).</summary>
        public double Startled = double.NaN;
        /// <summary>Where he last saw or was told of the player, [x, z]; null for never.</summary>
        public double[] Last;
        public double SeenAt = double.NegativeInfinity;
        public double Next;
        public double HitSeen = double.NegativeInfinity;
        /// <summary>He lies on his bed, or is getting up from it: his body is his own until he stands (StageBed).</summary>
        public bool Lies;
        /// <summary>Freed, he comes along with the player (StoryStage.Free).</summary>
        public bool Follows;
        /// <summary>He let the man in the coat in himself, or stood by: he has had his look at him, and does not look again while that man bears himself as one of theirs. Over with the first thing that is not so.</summary>
        public bool Expected;
        internal double StuckSince = double.NaN;
        internal double[] StoodAt;
        /// <summary>Let go, how far on his way he was when he was last heard, the point he made for and what was left to it (m): held up, he makes no noise.</summary>
        internal int HeardLeg = -1;
        internal double HeardLeft;
        /// <summary>Newly up from his bed: until then he stands and looks toward what woke him.</summary>
        public double LooksUntil = double.NegativeInfinity;
        internal string RiseStage;
        /// <summary>While he searches where he stands: the way he looks (a yaw); null: his post's facing.</summary>
        public double? Watch;
        /// <summary>The search he is on (StorySearch); null: none.</summary>
        /// <summary>He follows prints (StoryTracks); null: he does not.</summary>
        public StoryTracker Tracker;
        /// <summary>The way he went when he was called away (StoryTrail).</summary>
        public readonly StoryTrail Trail = new StoryTrail();
        public StorySearch Search;
        /// <summary>He kneels to look under something: his eyes are near the floor.</summary>
        public bool Kneels;
        /// <summary>He stands at the mouth of a hole the player is in and strikes into it; when his next blow may come.</summary>
        internal bool Takes;
        internal double Blow;
        internal double Pulled, ViaAt;
        internal double[] Via;
        /// <summary>Spent by a chase: he does not run until his breath is back. When he last paid for it.</summary>
        internal bool Spent;
        internal double Paid = double.PositiveInfinity;
    }

    /// <summary>How the player carries himself now, as the minds read it.</summary>
    public struct StorySigns
    {
        public double Speed;
        public bool Running;
        /// <summary>On hands and knees, or down.</summary>
        public bool Low;
        public bool Lit;
        public bool SteelUp;
        public bool BareHead;
        public bool Coat;
        public bool Bowl;
        public double Harness;
    }

    public sealed class StoryMinds
    {
        public readonly StoryMindsConfig Config;
        public readonly List<StoryMind> Minds = new List<StoryMind>();
        /// <summary>What changed, newest last (at most 200): "time id from>to why".</summary>
        public readonly List<string> Log = new List<string>();

        private double[] _playerWas;
        private double _playerWasAt = double.NaN;
        private double _speed;

        public StoryMinds(StoryMindsConfig config) { Config = config ?? new StoryMindsConfig(); }

        /// <summary>The minds of a place's men, each at his post. The men are the world's fighters after the player, in the place's order.</summary>
        public static StoryMinds Make(StoryLevel level, StoryPlace place, World world)
        {
            var minds = new StoryMinds(StoryMindsConfig.Of(level.Minds)) { Place = place, Rain = level.Settings.Rain };
            for (int i = 0; i < place.Men.Count; i++)
            {
                StoryMan man = place.Men[i];
                minds.Minds.Add(new StoryMind { Tracker = man.Tracks != null ? new StoryTracker { After = man.Tracks.Value, Reads = man.Reads } : null, Warms = man.Warms, Id = man.Id, Fighter = i + 1, Kind = man.Kind, Post = man.Post, Facing = man.Facing, Patrol = man.Patrol, Lantern = man.Lantern, Lies = man.Sleeps, Found = man.LiesDead, State = man.LiesDead ? "dead" : man.Sleeps ? "sleep" : man.Patrol != null && man.Patrol.Count > 1 ? "patrol" : "post", Since = world.Time });
            }
            minds.Prints.Trodden = place.Trodden;
            if (minds.Config.Lee != null) minds.Prints.Lee = StoryPlace.Way(minds.Config.Lee);
            minds.Hold(world);
            return minds;
        }

        /// <summary>The searches of the place (StorySearch), and its sounds that are not steps.</summary>
        public readonly List<StorySearch> Searches = new List<StorySearch>();
        public readonly StorySounds Sounds = new StorySounds();
        /// <summary>The player's prints in the snow, for who tracks.</summary>
        public readonly StoryPrints Prints = new StoryPrints();
        internal void Tell(World world, StoryMind mind, string what)
        {
            if (Log.Count >= 200) Log.RemoveAt(0);
            Log.Add(world.Time.ToString("0.00", CultureInfo.InvariantCulture) + " " + mind.Id + " " + what);
        }
        /// <summary>The player's breath; null where the level does not ask for it.</summary>
        public StoryBreath Breath;
        /// <summary>His scream as he is run down; null where the level does not ask for it.</summary>
        public StoryScream Scream;
        /// <summary>The player holds his breath now (the screen says).</summary>
        public bool HoldsBreath;
        private double _breathAt = double.NaN;
        private double _searchNext;

        private bool Tracked => Minds.Exists(m => m.Tracker != null);

        /// <summary>The searches set on their courses: which course, by the night's seed and the deaths so far; where in it, by the fire he wakes at (null: the night's beginning).</summary>
        public void SetSearches(World world, int turn, string wake)
        {
            Searches.Clear();
            foreach (StoryMind mind in Minds) mind.Search = null;
            foreach (StorySearchers pair in Place.Searches)
            {
                var search = new StorySearch(pair, Place, turn, world.Time, wake);
                Searches.Add(search);
                foreach (string man in pair.Men)
                {
                    StoryMind mind = Of(man);
                    if (mind == null) continue;
                    mind.Search = search;
                    if (mind.State == "post") mind.State = "patrol";
                }
            }
        }

        // His course is what he does; who has gone all of one that does not begin again, and has a round or prints of his own, takes that up.
        private static bool Errand(StoryMind mind) => mind.Search != null && !(mind.Search.Done && (mind.Tracker != null || mind.Patrol != null && mind.Patrol.Count > 1));

        /// <summary>A cry at a point of the ground: the pairs that idle at their fire and whose quarter it comes from go to see, and back to the fire.</summary>
        public void Cried(World world, double x, double z)
        {
            foreach (StorySearch search in Searches) search.Called(world, x, z);
        }

        /// <summary>A searcher has him, by hand or by spear: he is given to the fight as one who has seen him.</summary>
        internal void Found(World world, StoryMind mind, string how)
        {
            Fighter me = world.Fighters[0];
            mind.Last = new[] { X(me), Z(me) };
            if (mind.State != "alert") Alarm(world, mind, world.Fighters[mind.Fighter], how);
        }

        /// <summary>Whether the smoke between two points leaves nothing to be seen: each stretch of it takes its share of the way one sees in it.</summary>
        public bool Smoked(double ax, double az, double bx, double bz, double y)
        {
            if (Place == null || Place.Smoke.Count == 0) return false;
            double length = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)), lost = 0;
            for (int i = 0; i < Place.Smoke.Count; i++) lost += Place.Smoke[i].Share(ax, az, bx, bz, y) * length / Math.Max(0.1, Place.Smoke[i].Sight);
            return lost >= 1;
        }

        /// <summary>The sounds that are not steps the player hears now (made in the last `within` seconds), the nearest first.</summary>
        public List<StorySound> Heard(World world, double within = 0.6)
        {
            var heard = new List<StorySound>();
            Fighter me = world.Fighters[0];
            foreach (StorySound sound in Sounds.Last)
            {
                if (world.Time - sound.Time > within) continue;
                double dx = sound.X - X(me), dy = sound.Y - Eye(me), dz = sound.Z - Z(me), apart = Math.Sqrt(dx * dx + dy * dy + dz * dz), reach = sound.Reach * Hush(me);
                if (apart > reach) continue;
                // (boards that give are themselves what sounds, below as above: for who lies under them they are not in the way)
                double from = sound.Kind == "creak" && Eye(me) < sound.Y ? sound.Y - 0.3 : sound.Y + 0.6;
                reach *= Through(world, X(me), Eye(me), Z(me), sound.X, from, sound.Z);
                if (apart > reach) continue;
                sound.Near = 1 - apart / reach;
                heard.Add(sound);
            }
            heard.Sort((a, b) => b.Near.CompareTo(a.Near));
            return heard;
        }

        /// <summary>How long a man must have been silent for his next word to begin with his throat (s).</summary>
        public const double Silence = 4;

        /// <summary>A man says something: his voice, or after a silence first his throat, which is louder (no cough of a masked man's: he is breath).</summary>
        internal void Speak(World world, Fighter man)
        {
            if (!NeckHold.CanCry(man)) return;
            bool silent = true;
            foreach (StorySound sound in Sounds.Last) if (sound.Kind == "talk" && sound.Fighter == man.Id && world.Time - sound.Time <= Silence) silent = false;
            bool masked = Place != null && man.Id > 0 && man.Id <= Place.Men.Count && Place.Men[man.Id - 1].Work?.Set == "breath-mask";
            Sounds.Make(world, "talk", man, silent && !masked && Config.Cough > 0 ? Config.Cough : Config.Talk);
        }

        // What is left of a sound's reach past what stands between (1: nothing does): each wall by what it is of and how thick, 20 dB a tenfold of the way; or one share for every wall.
        private double Through(World world, double ax, double ay, double az, double bx, double by, double bz)
        {
            if (!Terrain.RayBlocked(world.Arena.Terrain, new[] { ax, az }, new[] { bx, bz }, ay, by)) return 1;
            if (!Config.WallsByStuff || Place == null) return Config.ThroughWall;
            if (_ear == null) _ear = new StoryEar(Place) { Posts = 1, Most = Config.WallsMost };
            return Math.Pow(10, -_ear.Between(new[] { ax, ay, az }, new[] { bx, by, bz }, null).Loss / 20);
        }

        private double Through(World world, Fighter a, Fighter b) => Through(world, X(a), Eye(a), Z(a), X(b), Eye(b), Z(b));

        private StoryEar _ear;

        /// <summary>The place whose ground sounds under a foot, and whether it rains on it (rain covers a share of every step).</summary>
        public StoryPlace Place;
        public bool Rain;

        /// <summary>The mind of the man of that id; null for none.</summary>
        public StoryMind Of(string id) => Minds.Find(m => m.Id == id);

        /// <summary>Whether anyone has the player now.</summary>
        public bool AnyAlert() => Minds.Exists(m => m.State == "alert");

        // (of the household, or the leaguer's own: he sees and hears nothing that matters and stands where he is)
        private static bool Grey(StoryMind mind) => mind.Kind == "servant" || mind.Kind == "camp";

        private static bool AtPeace(StoryMind mind) => Grey(mind) || mind.State == "post" || mind.State == "patrol" || mind.State == "return" || mind.State == "free";

        /// <summary>Every man not alert is the minds' to move (`driven`: the fight AI leaves him be); after a load too.</summary>
        public void Hold(World world)
        {
            for (int i = 0; i < Minds.Count; i++)
            {
                Fighter fighter = world.Fighters[Minds[i].Fighter];
                bool alert = Minds[i].State == "alert";
                fighter.Driven = !alert;
                fighter.Walking = !alert;
                if (AtPeace(Minds[i])) StageCalm.Settled(fighter);
            }
        }

        // ---- The player's signs --------------------------------------------------------------------------------------------------------

        /// <summary>The player's pace as the minds last measured it (m/s); a test may set it.</summary>
        public double Speed { get => _speed; set => _speed = value; }

        /// <summary>The pace his feet sound at where he pushes against something (m/s): asked to run, asked to walk.</summary>
        public const double PushRun = 1.8, PushWalk = 0.6;

        /// <summary>How the player carries himself: pace from where he was a look ago, light from a lit torch or the mark "light", the rest from his gear and the marks.</summary>
        public StorySigns Signs(World world, StoryFacts facts)
        {
            Fighter me = world.Fighters[0];
            GearTraits gear = me.Body?.Gear;
            // (Who runs or walks against a wall gets nowhere and is not still: his feet scrape and his hands beat on it, about as loud as a step at half the pace he asks. He was silent, and could
            // stand pushing in a corner a man's length from a listener.)
            double pushes = me.State == "up" && me.Crawling != true && me.Move > 0.05 ? (me.RunMode == true ? PushRun : PushWalk * Math.Min(1, (me.WalkSpeed ?? 1.3) / 1.3)) : 0;
            return new StorySigns
            {
                Speed = Math.Max(_speed, pushes),
                Running = _speed >= Config.RunSpeed || me.RunMode == true,
                Low = me.Crawling == true || me.State != "up",
                Lit = facts.Marks.Contains("light") || Flame.LitTorch(me) != null,
                SteelUp = facts.Marks.Contains("steel_up") || me.Weapon == null || !me.Weapon.Held,
                BareHead = facts.Marks.Contains("bare_head") || (gear != null && (gear.Helmet == null || !(gear.Helmet.Mass >= StoryMindsConfig.Iron))),
                Coat = facts.Held.Contains(Config.CoatItem),
                Bowl = facts.Held.Contains(Config.BowlItem),
                Harness = Harness(me),
            };
        }

        /// <summary>How long he has stood stopped before something too low to go under on his feet (s); 0: he does not.</summary>
        public double Stooped { get; private set; }

        private void Pace(World world)
        {
            Fighter me = world.Fighters[0];
            double x = X(me), z = Z(me);
            if (_playerWas != null && world.Time > _playerWasAt)
            {
                double gone = Math.Sqrt((x - _playerWas[0]) * (x - _playerWas[0]) + (z - _playerWas[1]) * (z - _playerWas[1])), now = gone / (world.Time - _playerWasAt);
                // (put somewhere, not gone there: no legs cover that, and no step was heard)
                if (gone > 2 && now > 14) { now = 0; _speed = 0; }
                // (Smoothed over a few steps: a stride's own sway is not a run.)
                _speed += (now - _speed) * Math.Min(1, (world.Time - _playerWasAt) * 6);
                // (asked to go on, bent as low as he can, and gets nowhere: what hangs before him is too low for a man on his feet)
                bool stopped = me.State == "up" && me.Crawling != true && me.Move > 0.05 && me.Stoops > 0.9 && _speed < 0.25;
                // (he sways back a hand now and then as he pushes: that is no new beginning)
                Stooped = stopped ? Stooped + (world.Time - _playerWasAt) : Math.Max(0, Stooped - (world.Time - _playerWasAt));
            }
            _playerWas = new[] { x, z };
            _playerWasAt = world.Time;
            _now = world.Time;
        }

        // ---- Seeing and hearing --------------------------------------------------------------------------------------------------------

        internal static double X(Fighter f) => f.X[P.Pelvis * 3];
        internal static double Z(Fighter f) => f.X[P.Pelvis * 3 + 2];
        // (a man lying has his hips on the ground)
        private static double Feet(Fighter f) => f.X[P.Pelvis * 3 + 1] - (f.State == "down" ? 0.12 : 0.9);
        private static double Eye(Fighter f) => f.X[P.Head * 3 + 1];

        // (as a sound goes: a man a floor below is not at one's feet)
        private static double Apart(Fighter a, Fighter b) => Math.Sqrt((X(a) - X(b)) * (X(a) - X(b)) + (Z(a) - Z(b)) * (Z(a) - Z(b)) + (Feet(a) - Feet(b)) * (Feet(a) - Feet(b)));

        private static bool Line(World world, Fighter a, Fighter b, double? eye = null) =>
            !Terrain.RayBlocked(world.Arena.Terrain, new[] { X(a), Z(a) }, new[] { X(b), Z(b) }, eye ?? Eye(a), Eye(b));

        // His eyes' height as he looks, where it is not his head's: near the floor as he kneels.
        private static double? EyeOf(StoryMind mind, Fighter fighter) => mind.Kneels ? Feet(fighter) + 0.45 : (double?)null;

        private static bool Slit(Fighter fighter, StoryMind mind) => mind.Kind == "thing" || fighter.Body?.Gear?.HeadLocked == true;

        /// <summary>Whether the one in the iron lets this man be: bareheaded, the bowl in his hands, no steel out.</summary>
        public bool BowlPasses(StoryMind mind, StorySigns signs) => mind.Kind == "thing" && signs.Bowl && signs.BareHead && signs.SteelUp;

        /// <summary>Whether the coat is passing him off now: worn, at a walk, unlit, steel put up.</summary>
        public static bool CoatWorks(StorySigns signs) => signs.Coat && !signs.Running && !signs.Lit && signs.SteelUp;

        /// <summary>How soon eyes are blinded by a light, and how soon they come back in the dark (s, to within a third): at once, and most of it in half a minute (estimates; the full way back takes far longer).</summary>
        public const double Blinds = 0.3, Clears = 12;

        // The light his eyes are set for: what lies two steps before him where he looks. He comes out of torchlight and sees next to nothing in a dark room; whoever stands there and goes on looking sees more
        // from second to second. Only near the player: nobody asks elsewhere.
        private void See(World world, StoryLevel level, StoryMind mind, Fighter fighter, Fighter me)
        {
            if (Apart(me, fighter) > 30) { mind.Eyes = double.NaN; return; }
            double before = LitAt(world, level, X(fighter) + Math.Cos(fighter.Yaw) * 1.5, Z(fighter) - Math.Sin(fighter.Yaw) * 1.5, Feet(fighter) + 0.5, 0.8);
            double dt = Math.Max(0, world.Time - mind.EyesAt);
            mind.EyesAt = world.Time;
            if (double.IsNaN(mind.Eyes)) mind.Eyes = before;
            else mind.Eyes += (before - mind.Eyes) * (1 - Math.Exp(-dt / (before > mind.Eyes ? Blinds : Clears)));
        }

        // What he stands in, for the glare: the light his eyes are set for, or, for a place that does not say how a man is seen in the dark, the light on him.
        private double Own(World world, StoryLevel level, StoryMind mind, Fighter fighter) => Config.Stance != null && !double.IsNaN(mind.Eyes) ? mind.Eyes : LitOn(world, level, fighter);

        /// <summary>How far this man makes the player out now (m): by the light on the player, a carried light from further; the slit's short way.</summary>
        public double SightRange(StoryMind mind, Fighter fighter, double lit, StorySigns signs, double own = 0)
        {
            double range = Slit(fighter, mind) ? Config.HelmetRange : Config.Range;
            if (mind.State == "patrol" && !Errand(mind) && mind.Tracker?.Bent(_now) == true) range = Math.Min(range, StoryTracker.Down);
            if (signs.Lit) return range * Config.LightFar;
            double share = Math.Max(0, Math.Min(1, (lit - Config.Dark) / (1 - Config.Dark)));
            // (glare: he stands in more light than the man he looks for)
            double eyes = own > lit ? Math.Max(0, 1 - Config.Glare * (own - lit)) : 1;
            share *= eyes;
            if (Config.Stance != null)
            {
                // (and what he makes out where there is no light at all, the same: whoever comes out of torchlight and puts his head into a dark room sees less of it than one who has stood in the dark)
                double dark = Math.Max(Config.Near, Config.Stance[signs.Low ? 3 : signs.Running ? 0 : signs.Speed < Config.Still ? 2 : 1] * eyes);
                return Math.Min(range, dark) + Math.Max(0, range - dark) * share;
            }
            return Config.Near + Math.Max(0, range - Config.Near) * share;
        }

        /// <summary>
        /// How much of a light at a height over (ax, az) comes to somebody at (x, z), from his height `y` to `tall` over it: the share of him that no wall stands before, so that a low one leaves his
        /// head and shoulders in the light. By the line the searchers' eyes go by. (Not from the first hand's breadth of it: a lamp on a wall, coals in their bed.)
        /// </summary>
        private static double Reaches(World world, double ax, double az, double high, double x, double z, double y, double tall)
        {
            double dx = x - ax, dz = z - az, apart = Math.Sqrt(dx * dx + dz * dz);
            if (apart <= 0.4 || world.Arena?.Terrain == null) return 1;
            var from = new[] { ax + dx * 0.4 / apart, az + dz * 0.4 / apart };
            var to = new[] { x, z };
            int parts = tall > 0.3 ? 3 : 1, seen = 0;
            for (int i = 0; i < parts; i++) if (!Terrain.RayBlocked(world.Arena.Terrain, from, to, high, y + (parts > 1 ? tall * i / (parts - 1) : 0))) seen++;
            return (double)seen / parts;
        }

        // How high one of the place's lights burns: over the floor it is given, else over the ground it stands on, as far as the file says or as its kind is drawn (Player/Story/StoryGround.Lamp).
        private static double Burns(World world, StoryLight light)
        {
            double floor = light.Y ?? (world.Arena?.Terrain == null ? 0 : Terrain.TerrainLand(world.Arena.Terrain, light.At[0], light.At[1]));
            if (double.IsInfinity(floor)) floor = 0;
            if (light.High.HasValue) return floor + light.High.Value;
            switch (light.Show)
            {
                case "ember": return floor + 0.25;
                case "watchfire": return floor + 0.5;
                case "brazier": return floor + 1.15;
                case "cresset": return floor + 2.1;
                case null: return floor + 2.3;
                default: return floor + 1.6;
            }
        }

        /// <summary>The light on a man now, over all of him that stands in it: from his knees to his eyes on his feet, from his hips where he lies or creeps.</summary>
        public double LitOn(World world, StoryLevel level, Fighter man)
        {
            double y = man.State != "up" || man.Crawling == true ? man.X[P.Pelvis * 3 + 1] : Feet(man) + 0.5;
            return LitAt(world, level, X(man), Z(man), y, Math.Max(0, Eye(man) - y));
        }

        /// <summary>
        /// The light at a point now: the place's (the area's own and its lights), lifted by every lantern a living man carries near it; none of them through a wall. `tall`: how far over that height
        /// whoever is asked for stands (a low wall leaves the rest of him lit); 0: that point alone.
        /// </summary>
        public double LitAt(World world, StoryLevel level, double x, double z, double y, double tall = 0)
        {
            _now = world.Time;
            double lit = Math.Max(Place == null ? 1 : Place.LitAt(level, x, z, y, Config.LampWalls ? light => Reaches(world, light.At[0], light.At[1], Burns(world, light), x, z, y, tall) : (Func<StoryLight, double>)null), FlashAt(x, z, y));
            for (int i = 0; i < Minds.Count; i++)
            {
                StoryMind mind = Minds[i];
                if (mind.Lantern == null || mind.State == "dead" || mind.Fighter >= world.Fighters.Count) continue;
                Fighter man = world.Fighters[mind.Fighter];
                if (Math.Abs(y - Feet(man)) > 3) continue;
                double apart = Math.Sqrt((x - X(man)) * (x - X(man)) + (z - Z(man)) * (z - Z(man)));
                double cast = mind.Lantern[1] * (1 - apart / mind.Lantern[0]);
                if (apart >= mind.Lantern[0] || cast <= lit) continue;
                if (Config.LampWalls) cast *= Reaches(world, X(man), Z(man), Feet(man) + (mind.Kneels ? 0.45 : 1.2), x, z, y, tall);
                lit = Math.Max(lit, cast);
            }
            return lit;
        }

        /// <summary>The lanterns and torches carried now, for the screen: [x, y, z, reach, lit, torch] each: a lantern's place in the hand, a lit torch's the middle of its burning head (torch 1).</summary>
        public double[][] Lanterns(World world)
        {
            var list = new List<double[]>();
            foreach (StoryMind mind in Minds)
            {
                if (mind.Lantern == null || mind.State == "dead" || mind.Fighter >= world.Fighters.Count) continue;
                Fighter man = world.Fighters[mind.Fighter];
                Weapon torch = Flame.LitTorch(man) ?? Flame.LitTorch(man, true);
                if (torch != null)
                {
                    // (where it burns whoever it touches: the screen's flame stands there too)
                    TorchFirePoints fire = Flame.TorchFire(world.Tables, man, torch, new TorchFirePoints());
                    list.Add(new[] { (fire.Base[0] + fire.Tip[0]) / 2, (fire.Base[1] + fire.Tip[1]) / 2, (fire.Base[2] + fire.Tip[2]) / 2, mind.Lantern[0], mind.Lantern[1], 1 });
                    continue;
                }
                list.Add(new[] { X(man) + Math.Cos(man.Yaw) * 0.35, Feet(man) + 1.0, Z(man) - Math.Sin(man.Yaw) * 0.35, mind.Lantern[0], mind.Lantern[1], 0 });
            }
            return list.ToArray();
        }

        /// <summary>
        /// Who of the watch would make the player out if he stood at a point now, as he carries himself (the proof's question before a step): null for nobody, else
        /// the man and why. The same rule as Sees, with the point for the player's place.
        /// </summary>
        public string WouldSee(World world, StoryLevel level, StoryFacts facts, double x, double z, double feet)
        {
            StorySigns signs = Signs(world, facts);
            double lit = signs.Lit ? 1 : LitAt(world, level, x, z, feet + 0.5, signs.Low ? 0 : 1.1);
            foreach (StoryMind mind in Minds)
            {
                if (mind.State == "dead" || mind.State == "free" || Grey(mind) || mind.Fighter >= world.Fighters.Count) continue;
                Fighter fighter = world.Fighters[mind.Fighter];
                if (fighter.State == "out" || fighter.Dormant == true) continue;
                double dx = x - X(fighter), dz = z - Z(fighter), apart = Math.Sqrt(dx * dx + dz * dz);
                if (apart > Config.Near)
                {
                    if (apart > SightRange(mind, fighter, lit, signs, Own(world, level, mind, fighter))) continue;
                    double cone = mind.State == "alert" ? (Config.LosesBySight && apart > 3 ? Math.Max(Config.SearchCone, Config.Cone) : 360) : Slit(fighter, mind) ? Config.HelmetCone : mind.State == "search" ? Config.SearchCone : Config.Cone;
                    if (cone < 360 && (Math.Cos(fighter.Yaw) * dx - Math.Sin(fighter.Yaw) * dz) / apart < Math.Cos(cone * Math.PI / 360)) continue;
                }
                else if (!Beside(world, signs, mind, fighter, dx, dz, apart)) continue;
                if (Terrain.RayBlocked(world.Arena.Terrain, new[] { X(fighter), Z(fighter) }, new[] { x, z }, Eye(fighter), feet + 1.5)) continue;
                return mind.Id + " would see him (" + apart.ToString("0.0", CultureInfo.InvariantCulture) + " m off, light " + lit.ToString("0.00", CultureInfo.InvariantCulture) + ")";
            }
            return null;
        }

        /// <summary>
        /// Something moves that a hand elsewhere moved (the portcullis rises at the Gate, the windlass is up the pend): of the guards who hear it there, the one
        /// nearest its cause goes to see; the others stay where they stand, turned toward the cause, and look that way while a search lasts.
        /// </summary>
        public void Moved(World world, double x, double z, double reach, double[] cause, string why)
        {
            var heard = new List<StoryMind>();
            foreach (StoryMind mind in Minds)
            {
                if (mind.Kind != "guard" || (mind.State != "post" && mind.State != "patrol" && mind.State != "return")) continue;
                Fighter man = world.Fighters[mind.Fighter];
                if (man.Dormant == true || man.State == "out" || Slit(man, mind)) continue;
                if (Math.Sqrt((X(man) - x) * (X(man) - x) + (Z(man) - z) * (Z(man) - z)) <= reach) heard.Add(mind);
            }
            heard.Sort((a, b) => Flat(world.Fighters[a.Fighter], cause).CompareTo(Flat(world.Fighters[b.Fighter], cause)));
            for (int i = 0; i < heard.Count; i++)
            {
                Fighter man = world.Fighters[heard[i].Fighter];
                heard[i].Last = i == 0 ? new[] { cause[0], cause[1] } : new[] { X(man), Z(man) };
                Set(world, heard[i], man, "search", why);
                if (i > 0) heard[i].Watch = Math.Atan2(-(cause[1] - Z(man)), cause[0] - X(man));
            }
        }

        /// <summary>
        /// A noise that is not a step (a deed's: the windlass): every guard at his post, on his round or walking home who hears it goes to look where it came from.
        /// Heard within `reach`; through a wall within the wall's share of it.
        /// </summary>
        public void Sound(World world, double x, double z, double feet, double reach, string why)
        {
            if (reach <= 0) return;
            foreach (StoryMind mind in Minds)
            {
                if (mind.Kind != "guard" || (mind.State != "post" && mind.State != "patrol" && mind.State != "return" && mind.State != "search" && mind.State != "sleep")) continue;
                Fighter man = world.Fighters[mind.Fighter];
                if (man.Dormant == true || man.State == "out" || Slit(man, mind)) continue;
                double apart = Math.Sqrt((X(man) - x) * (X(man) - x) + (Z(man) - z) * (Z(man) - z));
                if (apart > reach * (mind.State == "sleep" ? Config.SleepHears : 1)) continue;
                if (apart > reach * Through(world, X(man), Eye(man), Z(man), x, feet + 1.5, z)) continue;
                mind.Last = new[] { x, z };
                if (mind.State == "search") mind.Since = world.Time; else Set(world, mind, man, "search", why);
            }
        }

        /// <summary>Whether this man sees the player now.</summary>
        public bool Sees(World world, StoryLevel level, StoryPlace place, StoryFacts facts, StoryMind mind)
        {
            if (mind.State == "sleep" || (mind.Lies && world.Fighters[mind.Fighter].State != "up")) return false;
            Fighter fighter = world.Fighters[mind.Fighter], me = world.Fighters[0];
            StorySigns signs = Signs(world, facts);
            if (BowlPasses(mind, signs) && mind.State != "alert") return false;
            double dx = X(me) - X(fighter), dz = Z(me) - Z(fighter);
            double apart = Math.Sqrt(dx * dx + dz * dz);
            double lit = signs.Lit ? 1 : LitOn(world, level, me);
            // (the man in the iron knows that coat: it is his gaolers')
            if (mind.Kind != "thing" && CoatWorks(signs) && mind.State != "alert" && !(!mind.Expected && apart <= Config.CoatClose && lit >= Config.CoatLit)) return false;
            if (apart > Config.Near)
            {
                if (apart > SightRange(mind, fighter, lit, signs, Config.Glare > 0 ? Own(world, level, mind, fighter) : 0)) return false;
                double cone = mind.State == "alert" ? (Config.LosesBySight && apart > 3 ? Math.Max(Config.SearchCone, Config.Cone) : 360) : Slit(fighter, mind) ? Config.HelmetCone : mind.State == "search" ? Config.SearchCone : Config.Cone;
                if (cone < 360)
                {
                    double ahead = (Math.Cos(fighter.Yaw) * dx - Math.Sin(fighter.Yaw) * dz) / apart;
                    if (ahead < Math.Cos(cone * Math.PI / 360)) return false;
                }
            }
            else if (!Beside(world, signs, mind, fighter, dx, dz, apart)) return false;
            if (apart > Config.Near && Smoked(X(fighter), Z(fighter), X(me), Z(me), Eye(me))) return false;
            return Line(world, fighter, me, EyeOf(mind, fighter));
        }

        // Within arm's reach and a little more of him: before him he is made out in any light; at his back only if his step is heard there, or he is all but touched.
        private bool Beside(World world, StorySigns signs, StoryMind mind, Fighter fighter, double dx, double dz, double apart)
        {
            if (mind.State == "alert" || apart <= Config.Touch) return true;
            double cone = Slit(fighter, mind) ? Config.HelmetCone : mind.State == "search" ? Config.SearchCone : Config.Cone;
            if ((Math.Cos(fighter.Yaw) * dx - Math.Sin(fighter.Yaw) * dz) / apart >= Math.Cos(cone * Math.PI / 360)) return true;
            return Noise(world, signs) >= apart;
        }

        /// <summary>How far the player is heard now (m), in the open: nothing while he is still; a walk, a run; further in harness.</summary>
        public double Noise(StorySigns signs)
        {
            if (signs.Speed < Config.Still) return 0;
            double pace = signs.Running ? Config.Run : Config.Walk * Math.Pow(Math.Min(1, signs.Speed / 1.4), Config.Soft);
            return Clad(pace, signs.Speed, signs.Harness);
        }

        // His feet and his plates together (as two sounds add).
        private double Clad(double feet, double speed, double harness)
        {
            if (!(Config.Plates > 0)) return feet * (1 + Config.HarnessGain * harness);
            double plates = Config.Plates * Math.Sqrt(harness) * Math.Min(2, speed / 1.4);
            return Math.Sqrt(feet * feet + plates * plates);
        }

        /// <summary>What he wears, as a share of a full harness (HarnessFull kg). (ExtraMass is a share of his own weight, not kg.)</summary>
        public double Harness(Fighter man) => man.Body?.Gear == null ? 0 : Math.Min(1, (Config.WeighsKit ? Kit(man) : man.Body.Gear.ExtraMass) / Config.HarnessFull);

        /// <summary>The weight of what he wears (kg).</summary>
        public static double Kit(Fighter man) => man.Body.Gear.ExtraMass * (man.Body.MassKg ?? 0);

        /// <summary>How far a step is heard (m): by its pace and the harness on the man (0 to 1), times the ground it falls on, less what the rain covers.
        /// `treads`: he sets his feet down as he likes (the watch on its round: half its pace is three quarters as loud); else a slow step is a quiet one, as the player means it (Soft).</summary>
        public double Step(double speed, bool running, double harness, Fighter on, bool treads = false)
        {
            if (speed < Config.Still) return 0;
            double pace = running ? Config.Run : Config.Walk * Math.Pow(Math.Min(1, speed / 1.4), treads ? Config.Tread : Config.Soft);
            double wet = Wet(on);
            return Clad(pace, speed, harness) * (wet > 0 ? Splash(wet) : Place?.NoiseAt(X(on), Z(on), Feet(on) + 0.5)?.Loud ?? 1) * Hush(on);
        }

        /// <summary>The sea over a point of the ground (the stage's; null: none).</summary>
        public Func<double, double, double, double?> Water;

        /// <summary>How deep the sea stands over a man's feet (m).</summary>
        public double Wet(Fighter on) => Water?.Invoke(X(on), Feet(on) + 0.9, Z(on)) is double level ? Math.Max(0, level - Math.Min(on.X[P.LFoot * 3 + 1], on.X[P.RFoot * 3 + 1])) : 0;

        /// <summary>How much louder than on plain ground a step in the sea is: a film is a slap, to the knee it is a splash, deeper the legs push it aside with less noise.</summary>
        public double Splash(double deep) => deep < 0.02 ? 1 : deep < 0.5 ? 1 + (Config.Splash - 1) * Math.Min(1, 0.4 + deep * 1.2) : Math.Max(1, Config.Splash - (deep - 0.5) * (Config.Splash - 1));

        /// <summary>The ground under a man's foot by name, as it sounds: the sea's where he stands in it.</summary>
        public string GroundOf(Fighter on) => Wet(on) > 0.02 ? "water" : Place?.NoiseAt(X(on), Z(on), Feet(on) + 0.5)?.Name;

        /// <summary>The share of a step's reach that the night leaves where this man stands: what the rain covers (less under a roof) and what the surf covers (by his height over the sea).</summary>
        public double Hush(Fighter on) => (!Rain ? 1 : Roofed(on) ? Config.RoofHush : Config.RainHush) * (1 - (1 - Config.SurfHush) * Surf(on)) * StormHush();

        /// <summary>
        /// The storm over the place, as whoever stands the story gives it (the shared weather's course: the same storm for the same seed): how light it is now from
        /// lightning alone and how loud it is now, each 0 to 1, by the world's time (s). Null: no storm.
        /// </summary>
        public Func<double, double> StormLight, StormLoud;

        private double _now;

        /// <summary>The share of a sound's reach the storm leaves now (1 with no storm, or where the level does not ask).</summary>
        public double StormHush() => Config.Thunder > 0 && StormLoud != null ? 1 - Config.Thunder * Math.Max(0, Math.Min(1, StormLoud(_now))) : 1;

        /// <summary>The light a flash throws on a point now: under the open sky only.</summary>
        public double FlashAt(double x, double z, double y) =>
            Config.Flash > 0 && StormLight != null && (Place == null || !Place.CoveredAt(x, z, y)) ? Config.Flash * Math.Max(0, Math.Min(1, StormLight(_now))) : 0;

        /// <summary>Whether he stands under a roof (the place's covered boxes).</summary>
        public bool Roofed(Fighter on) => Place != null && Place.CoveredAt(X(on), Z(on), Feet(on) + 0.5);

        /// <summary>How much of the surf is at his ear, 1 on the strand to 0 on the top of the rock; 0 where the place has no sea.</summary>
        public double Surf(Fighter on)
        {
            if (Place?.Sea == null) return 0;
            double high = Feet(on) - Place.Sea.Value;
            return Math.Max(0, Math.Min(1, (Config.SurfHigh - high) / Math.Max(0.01, Config.SurfHigh - Config.SurfLow)));
        }

        /// <summary>How far the player's step is heard now, where he stands.</summary>
        public double Noise(World world, StorySigns signs) => Step(signs.Speed, signs.Running, signs.Harness, world.Fighters[0]);

        /// <summary>The steps of the watch that reach the player's ear now, the nearest first: each man walking, by the same rule as his own step.</summary>
        public List<StoryStep> Steps(World world)
        {
            var steps = new List<StoryStep>();
            Fighter me = world.Fighters[0];
            foreach (StoryMind mind in Minds)
            {
                if (mind.Fighter >= world.Fighters.Count) continue;
                Fighter man = world.Fighters[mind.Fighter];
                if (man.V == null || man.State == "out") continue;
                double vx = man.V[P.Pelvis * 3], vz = man.V[P.Pelvis * 3 + 2], speed = Math.Sqrt(vx * vx + vz * vz);
                double reach = Step(speed, speed >= Config.RunSpeed, Harness(man), man, true);
                if (reach <= 0) continue;
                double apart = Apart(me, man);
                if (apart > reach) continue;
                reach *= Through(world, man, me);
                if (apart > reach) continue;
                steps.Add(new StoryStep { Id = mind.Id, Fighter = man.Id, X = X(man), Y = Feet(man), Z = Z(man), Near = 1 - apart / reach, Reach = reach, Ground = GroundOf(man) });
            }
            steps.Sort((a, b) => b.Near.CompareTo(a.Near));
            return steps;
        }

        /// <summary>The sleepers within hearing of the player: the head of each [x, y, z] and his number.</summary>
        public double[][] Asleep(World world, double within = 13)
        {
            var asleep = new List<double[]>();
            Fighter me = world.Fighters[0];
            foreach (StoryMind mind in Minds)
            {
                if (mind.State != "sleep") continue;
                Fighter man = world.Fighters[mind.Fighter];
                if (Apart(me, man) <= within) asleep.Add(new[] { man.X[P.Head * 3], man.X[P.Head * 3 + 1], man.X[P.Head * 3 + 2], mind.Fighter });
            }
            return asleep.ToArray();
        }

        /// <summary>The men within hearing whose work is heard, while nothing troubles them: the right hand of each [x, y, z] (his head, where it is his breath) and his number.</summary>
        public double[][] AtWork(World world, double within = 45)
        {
            var at = new List<double[]>();
            Fighter me = world.Fighters[0];
            for (int i = 0; Place != null && i < Place.Men.Count && i < Minds.Count; i++)
            {
                Fighter man = world.Fighters[Minds[i].Fighter];
                if (Place.Men[i].Work == null || ((Minds[i].State == "alert" || Minds[i].State == "search") && !Place.Men[i].Work.Always) || man.State != "up" || Apart(me, man) > within) continue;
                int from = (Place.Men[i].Work.Set.StartsWith("breath", StringComparison.Ordinal) ? P.Head : P.RHand) * 3;
                at.Add(new[] { man.X[from], man.X[from + 1], man.X[from + 2], Minds[i].Fighter });
            }
            return at.ToArray();
        }

        /// <summary>How far off the nearest man of the watch is who is up and awake (m); infinite for none.</summary>
        public double Nearest(World world)
        {
            Fighter me = world.Fighters[0];
            double least = double.PositiveInfinity;
            foreach (StoryMind mind in Minds)
            {
                if (mind.State == "sleep" || mind.State == "dead" || mind.State == "free") continue;
                Fighter man = world.Fighters[mind.Fighter];
                if (man.Corner == "grey" || man.State == "out" || man.Dormant == true) continue;
                double dx = X(man) - X(me), dy = Eye(man) - Eye(me), dz = Z(man) - Z(me);
                least = Math.Min(least, Math.Sqrt(dx * dx + dy * dy + dz * dz));
            }
            return least;
        }

        /// <summary>The player's own step now, by the same rule: how far it is heard from where he stands (what he gives away); null while he is still.</summary>
        public StoryStep Own(World world, StoryFacts facts)
        {
            Fighter me = world.Fighters[0];
            double reach = Noise(world, Signs(world, facts));
            if (reach <= 0) return null;
            return new StoryStep { Fighter = me.Id, X = X(me), Y = Feet(me), Z = Z(me), Near = 1, Reach = reach, Ground = GroundOf(me) };
        }

        /// <summary>How far the player makes a man out at night with no light on him (m); a lit man from `Range`.</summary>
        public double PlayerDark = 8;

        /// <summary>The men the player has in sight now (fighters' numbers): a clear line, and near enough for the light the man stands in.</summary>
        public List<int> InSight(World world, StoryLevel level)
        {
            var seen = new List<int>();
            Fighter me = world.Fighters[0];
            foreach (StoryMind mind in Minds)
            {
                if (mind.Fighter >= world.Fighters.Count) continue;
                Fighter man = world.Fighters[mind.Fighter];
                double apart = Apart(me, man);
                double lit = LitOn(world, level, man);
                // (both have the same eyes: a man on the move is made out in the dark from as far as the watch makes out the player)
                double vx = man.RootVelocity[0], vz = man.RootVelocity[1], pace = Math.Sqrt(vx * vx + vz * vz);
                double dark = Config.Stance == null ? PlayerDark : Config.Stance[pace < Config.Still ? 2 : pace >= Config.RunSpeed ? 0 : 1];
                if (apart <= dark + (Config.Range * 1.5 - dark) * Math.Min(1, lit / 0.5) && Line(world, me, man)) seen.Add(mind.Fighter);
            }
            return seen;
        }

        /// <summary>Whether this man hears the player now, as something to look into.</summary>
        public bool Hears(World world, StoryFacts facts, StoryMind mind)
        {
            Fighter fighter = world.Fighters[mind.Fighter], me = world.Fighters[0];
            StorySigns signs = Signs(world, facts);
            if (BowlPasses(mind, signs)) return false;
            // (A man in the coat, walking, sounds like the relief.)
            if (CoatWorks(signs)) return false;
            double noise = Noise(world, signs) * (mind.State == "sleep" ? Config.SleepHears : 1);
            // (his breath, where he moves less loudly than he breathes; a man who stands and listens hears both from further)
            if (Breath != null) noise = Math.Max(noise, Breath.Reach * Hush(me));
            if (mind.State == "patrol" && (Errand(mind) ? mind.Search.Listening : mind.Tracker?.Listening(world.Time) ?? false)) noise *= Config.Listens;
            if (noise <= 0) return false;
            double apart = Apart(me, fighter);
            if (apart > noise) return false;
            return apart <= noise * (Config.WallsByStuff ? Through(world, fighter, me) : ByDoor(fighter, me)) || Line(world, fighter, me);
        }

        // The share of a step heard with no line between the two: a wall's, or a door's where the straight way between them goes through a door's opening
        // (shut or not: open, there is a line and nobody asks). A man who runs up to a shut gate is heard by the men behind it.
        private double ByDoor(Fighter a, Fighter b)
        {
            if (Config.ThroughDoor is not double door || Place == null) return Config.ThroughWall;
            double ax = X(a), az = Z(a), bx = X(b), bz = Z(b), low = Math.Min(Feet(a), Feet(b)), high = Math.Max(Feet(a), Feet(b)) + 1.8;
            foreach (StoryDoor d in Place.Doors)
            {
                if (d.Top < low || d.Bottom > high) continue;
                // (the segment against the door's box in the plan, slab by slab)
                double t0 = 0, t1 = 1;
                bool through = true;
                for (int k = 0; k < 2 && through; k++)
                {
                    double from = k == 0 ? ax : az, by = (k == 0 ? bx : bz) - from, least = d.At[k] - d.Size[k] / 2, most = d.At[k] + d.Size[k] / 2;
                    if (Math.Abs(by) < 1e-9) { through = from >= least && from <= most; continue; }
                    double u = (least - from) / by, v = (most - from) / by;
                    t0 = Math.Max(t0, Math.Min(u, v)); t1 = Math.Min(t1, Math.Max(u, v));
                    through = t0 <= t1;
                }
                if (through) return Math.Max(door, Config.ThroughWall);
            }
            return Config.ThroughWall;
        }

        // ---- The step ------------------------------------------------------------------------------------------------------------------

        /// <summary>The minds' step: run it every step of the simulation, before the fight AI thinks. Each man looks every `Every` seconds.</summary>
        public void Update(World world, StoryLevel level, StoryPlace place, StoryFacts facts)
        {
            Pace(world);
            Trail(world);
            Fighter me = world.Fighters[0];
            bool meUp = me.State != "out";
            Sounds.CoughReach = Config.Cough;
            Sounds.Step(world, place);
            if (Tracked) Prints.Step(world);
            if (Config.Screams) LiesStill(world, me);
            if (Config.Screams) (Scream ??= new StoryScream()).Step(world, this, world.Fighters[0].Body?.Inputs?.Sex);
            if (Config.Breath)
            {
                Breath ??= new StoryBreath();
                Breath.Step(world, this, HoldsBreath, double.IsNaN(_breathAt) ? 0 : Math.Max(0, Math.Min(0.1, world.Time - _breathAt)));
                _breathAt = world.Time;
            }
            if (world.Time >= _searchNext)
            {
                _searchNext = world.Time + Config.Every;
                foreach (StorySearch search in Searches) search.Step(world, this);
            }
            // (the played man stands on his guard only while somebody is after him or looks for him: out in the dark he stands as a man who waits)
            StageCalm.Stands(world.Fighters[0], !Minds.Exists(m => m.State == "alert" || m.State == "search"));
            for (int i = 0; i < Minds.Count; i++)
            {
                StoryMind mind = Minds[i];
                Fighter fighter = world.Fighters[mind.Fighter];
                if (mind.State == "dead") continue;
                StageCalm.Set(fighter, AtPeace(mind));
                if (fighter.State == "out") { Set(world, mind, fighter, "dead", "down"); continue; }
                if (InAHold(world, mind, fighter, me)) continue;
                if (mind.Lies) Rises(world, mind, fighter);
                if (Config.Chase && mind.State == "alert" && meUp && !mind.Takes) Runs(world, mind, fighter, me);
                if (fighter.Dormant == true || world.Time < mind.Next) continue;
                mind.Next = world.Time + Config.Every;
                if (mind.Follows) { Follow(world, mind, fighter); continue; }
                if (Grey(mind))
                {
                    if (i >= place.Men.Count || place.Men[i].Goes == null || !facts.Flags.Contains(place.Men[i].Goes.When) || !Goes(world, mind, fighter, place.Men[i].Goes)) Stand(fighter, mind.Facing);
                    continue;
                }
                if (mind.Kind == "thing" && facts.Flags.Contains(Config.FreedFlag))
                {
                    if (mind.State != "free") Set(world, mind, fighter, "free", "freed");
                    Stand(fighter, fighter.Yaw);
                    continue;
                }
                if (Config.Stance != null && Config.Glare > 0) See(world, level, mind, fighter, me);
                bool seen = meUp && Sees(world, level, place, facts, mind);
                if (!seen) Finds(world, level, mind, fighter);
                if (seen)
                {
                    mind.Last = new[] { X(me), Z(me) };
                    mind.SeenAt = world.Time;
                }
                double struck = Struck(fighter);
                bool hit = struck > mind.HitSeen;
                mind.HitSeen = Math.Max(mind.HitSeen, struck);
                // (out of his bed: he does nothing until he stands, and then first looks for what woke him)
                if (mind.Lies && mind.State != "sleep")
                {
                    if (hit && mind.State != "alert") Alarm(world, mind, fighter, "struck");
                    continue;
                }
                if (world.Time < mind.LooksUntil && !seen && !hit && mind.State == "search")
                {
                    if (meUp && Hears(world, facts, mind)) mind.Last = new[] { X(me), Z(me) };
                    mind.Since = world.Time;
                    Stand(fighter, Math.Atan2(-(mind.Last[1] - Z(fighter)), mind.Last[0] - X(fighter)) + Math.Sin((mind.LooksUntil - world.Time) * 2) * 0.35);
                    continue;
                }
                // (then his weapon from beside the bed, a step to it and a stoop, before he goes to see)
                if (world.Time < mind.LooksUntil + 6 && mind.State == "search" && !seen && !hit && StageBed.Own(world, fighter, 2.2) is Debris own)
                {
                    var lies = new[] { own.X[0], own.X[2] };
                    mind.Since = world.Time;
                    if (fighter.Pickup != null) Stand(fighter, fighter.Yaw);
                    else if (Flat(fighter, lies) > 0.45) Go(fighter, lies, Config.HomePace, false);
                    else { Stand(fighter, fighter.Yaw); Hands.StartPickup(world, fighter, own); }
                    continue;
                }
                if (!double.IsNaN(mind.Startled))
                {
                    if (world.Time < mind.Startled && !hit && mind.State != "alert") { Stand(fighter, Math.Atan2(-(mind.Last[1] - Z(fighter)), mind.Last[0] - X(fighter))); continue; }
                    mind.Startled = double.NaN;
                    if (mind.State != "alert" && meUp) { Alarm(world, mind, fighter, hit ? "struck" : "came upon him"); continue; }
                }
                else if (Config.Startle > 0 && seen && !hit && (mind.State == "patrol" || mind.State == "post") && Apart(me, fighter) <= StoryMindsConfig.StartleWithin)
                {
                    mind.Startled = world.Time + Config.Startle;
                    Tell(world, mind, "startled");
                    if (NeckHold.CanCry(fighter)) Sounds.Make(world, "shout", fighter, Config.Earshot);
                    Stand(fighter, Math.Atan2(-(mind.Last[1] - Z(fighter)), mind.Last[0] - X(fighter)));
                    continue;
                }
                if (mind.State == "alert" || mind.State == "search") mind.Trail.Keep(fighter);
                switch (mind.State)
                {
                    case "alert":
                        if (Config.LosesBySight && !seen && meUp && Hears(world, facts, mind)) mind.Last = new[] { X(me), Z(me) };
                        if (!meUp) Set(world, mind, fighter, "return", "he is down");
                        else if (!seen && world.Time - mind.SeenAt > Config.Lose) Set(world, mind, fighter, "search", "lost him");
                        // (bent down to it already, he does not lose him by standing up again)
                        else
                        {
                            if (Config.Screams) Takes(world, mind, fighter, me);
                            mind.Kneels = Config.Screams && Flat(fighter, mind.Last) < PeersFrom && Low(world, fighter, mind.Last[0], mind.Last[1]);
                        }
                        break;
                    case "search":
                        if (seen || hit) Alarm(world, mind, fighter, seen ? "saw him" : "struck");
                        else if (meUp && Hears(world, facts, mind)) { mind.Last = new[] { X(me), Z(me) }; mind.Since = world.Time; if (!(Config.LosesBySight && Brink(world, fighter, mind.Last))) Go(fighter, mind.Last, Config.SearchPace, true); else Stand(fighter, fighter.Yaw); }
                        else if (world.Time - mind.Since > Config.Search) {
                            Set(world, mind, fighter, "return", "calmed down");
                            // (he says so to whoever went with him: a voice in the dark, and it is over)
                            if (Config.Screams && mind.Kind == "guard") Speak(world, fighter);
                        }
                        else if (Config.LosesBySight && Brink(world, fighter, mind.Last)) Stand(fighter, Math.Atan2(-(mind.Last[1] - Z(fighter)), mind.Last[0] - X(fighter)) + Math.Sin((world.Time - mind.Since) * 1.3) * 0.5);
                        else if (Config.Screams && Peers(world, mind, fighter)) { }
                        else if (Flat(fighter, mind.Last) > 1.5) Go(fighter, mind.Last, Config.SearchPace, true);
                        else Stand(fighter, mind.Watch != null ? mind.Watch.Value + Math.Sin((world.Time - mind.Since) * 1.3) * 0.5 : mind.Facing + Math.Sin((world.Time - mind.Since) * 1.3) * 1.6);
                        break;
                    default:
                        if (seen || hit) Alarm(world, mind, fighter, seen ? "saw him" : "struck");
                        else if (meUp && Hears(world, facts, mind))
                        {
                            mind.Last = new[] { X(me), Z(me) };
                            Set(world, mind, fighter, "search", "heard him");
                        }
                        else if (mind.State == "return" && mind.Trail.Back(world, fighter, Config.HomePace)) { }
                        else if (mind.State == "return" && (mind.Search != null || mind.Tracker != null)) Set(world, mind, fighter, "patrol", "back to the search");
                        else if (mind.State == "patrol" && Errand(mind)) mind.Search.Move(world, this, mind, fighter);
                        else if (mind.State == "return")
                        {
                            if (Flat(fighter, new[] { mind.Post[0], mind.Post[2] }) > 0.7) Go(fighter, new[] { mind.Post[0], mind.Post[2] }, Config.HomePace, false);
                            else Set(world, mind, fighter, mind.Patrol != null && mind.Patrol.Count > 1 ? "patrol" : "post", "home");
                        }
                        else if (mind.State == "patrol" && mind.Tracker != null && mind.Tracker.Move(world, this, mind, fighter)) { }
                        else if (mind.State == "patrol")
                        {
                            // (on to the next point from where the straight way to it is free for his shoulders: near this one, else at it; after four seconds beside it anyhow)
                            double off = Flat(fighter, mind.Patrol[mind.Leg]);
                            int then = (mind.Leg + 1) % mind.Patrol.Count;
                            if (off >= 0.8) mind.Beside = double.NaN;
                            else if (double.IsNaN(mind.Beside)) mind.Beside = world.Time;
                            // (back at his fire: he warms himself before he goes round again)
                            if (mind.Leg == 0 && mind.Warms > 0 && off < 0.8 && world.Time > 5)
                            {
                                if (double.IsNaN(mind.WarmTill)) mind.WarmTill = world.Time + mind.Warms;
                                if (world.Time < mind.WarmTill) { Stand(fighter, mind.Facing); mind.Beside = double.NaN; break; }
                            }
                            else if (mind.Leg != 0) mind.WarmTill = double.NaN;
                            if (off < 0.2 || (off < 0.8 && (StoryTrail.Open(world, fighter, mind.Patrol[then]) || world.Time - mind.Beside > 4))) { mind.Leg = then; mind.Beside = double.NaN; }
                            Go(fighter, mind.Patrol[mind.Leg], Config.PatrolPace, false);
                        }
                        else Stand(fighter, mind.Facing);
                        break;
                }
            }
        }

        /// <summary>How far some men on the move together are heard (m), and how often the watch marks it anew (s).</summary>
        public double Crowd = 11, CrowdEvery = 3;
        private double _crowd = double.NegativeInfinity;

        // He was let go: his way, a point after a point, to where he stays. The watch hears them and goes after the noise. False once he is there.
        private bool Goes(World world, StoryMind mind, Fighter fighter, StoryGoes goes)
        {
            if (mind.State != "goes")
            {
                if (Flat(fighter, new[] { goes.Post[0], goes.Post[2] }) < 1.2) return false;
                Set(world, mind, fighter, "goes", "let go");
                mind.Leg = 0;
            }
            if (world.Time - mind.Since < goes.After) return false;
            while (mind.Leg < goes.Way.Count && Flat(fighter, goes.Way[mind.Leg]) < 0.7) mind.Leg++;
            double[] to = mind.Leg < goes.Way.Count ? goes.Way[mind.Leg] : new[] { goes.Post[0], goes.Post[2] };
            if (mind.Leg >= goes.Way.Count && Flat(fighter, to) < 0.7) return false;
            Go(fighter, to, 0.9, false);
            double left = Flat(fighter, to);
            if (world.Time >= _crowd + CrowdEvery && (mind.Leg != mind.HeardLeg || left < mind.HeardLeft - 0.7))
            {
                _crowd = world.Time;
                mind.HeardLeg = mind.Leg;
                mind.HeardLeft = left;
                Sound(world, X(fighter), Z(fighter), Feet(fighter), Crowd * Hush(fighter), "heard men on the move");
            }
            return true;
        }

        /// <summary>A roof lower than this over the floor no armed man goes under upright, helmet and all (m); from how near he looks in under it, and how far round it he goes for a side that is open (m).</summary>
        private const double TooLow = 1.7, PeersFrom = 2.4, Round = 1.6, TakesFrom = 1.1;

        private static bool Low(World world, Fighter fighter, double x, double z)
        {
            TerrainData terrain = world.Arena.Terrain;
            double floor = Terrain.FloorAt(terrain, x, z, Feet(fighter) + 1);
            return Terrain.UndersideAt(terrain, x, z, floor, 0.3, 0.45) - floor < TooLow;
        }

        // Whether he comes straight there on his feet: nothing at his hips or knees on either side, and no step on the way higher than a man climbs.
        private static bool Gets(World world, Fighter fighter, double tx, double tz) => Gets(world, X(fighter), Z(fighter), Feet(fighter), tx, tz);

        private static bool Gets(World world, double x, double z, double feet, double tx, double tz)
        {
            TerrainData terrain = world.Arena.Terrain;
            double dx = tx - x, dz = tz - z, far = Math.Sqrt(dx * dx + dz * dz), floor = Terrain.FloorAt(terrain, x, z, feet + 0.5);
            if (far < 0.2) return true;
            double sx = -dz / far * 0.3, sz = dx / far * 0.3, high = Math.Max(floor, Terrain.FloorAt(terrain, tx, tz, floor + 1)) + 0.7;
            for (int side = -1; side <= 1; side += 2)
                if (Terrain.RayBlocked(terrain, new[] { x + sx * side, z + sz * side }, new[] { tx + sx * side, tz + sz * side }, high, high)) return false;
            for (double along = 0.2; along < far; along += 0.2)
            {
                // (looked for from a man's hips up, or a stone too high for a step is not seen as one)
                double next = Terrain.FloorAt(terrain, x + dx * along / far, z + dz * along / far, floor + 1.1);
                if (!(Math.Abs(next - floor) < 0.46)) return false;
                // (and for his hips on either side: past a stone he does not step onto he goes a hip's width off)
                for (int side = along < 0.5 ? 2 : -1; side <= 1; side += 2)   // (not at once: he may stand against one now)
                    if (Terrain.FloorAt(terrain, x + dx * along / far + sx * side, z + dz * along / far + sz * side, floor + 1.1) - floor > 0.46) return false;
                floor = next;
            }
            return true;
        }

        // The nearest place to stand by a hole, on its open side: room for a man on his feet, the floor near that of the hole, and nothing between; null: none he gets to straight.
        private static double[] Mouth(World world, Fighter fighter, double x, double z, double round)
        {
            TerrainData terrain = world.Arena.Terrain;
            double[] best = null;
            double least = double.PositiveInfinity;
            for (int i = 0; i < 16; i++)
            {
                double turn = i * Math.PI / 8, sx = x + Math.Cos(turn) * round, sz = z + Math.Sin(turn) * round, far = Flat(fighter, new[] { sx, sz });
                double floor = Terrain.FloorAt(terrain, sx, sz, Feet(fighter) + 0.9);
                if (far >= least || !(Math.Abs(floor - Feet(fighter)) < 1.2) || Low(world, fighter, sx, sz) || Terrain.RayBlocked(terrain, new[] { sx, sz }, new[] { x, z }, floor + 0.45, floor + 0.45) || !Gets(world, fighter, sx, sz)) continue;
                least = far;
                best = new[] { sx, sz };
            }
            return best;
        }

        // A man who creeps and stays where he is lies down on his belly after a moment, breathing, and his head turns to what he hears nearest (or, where it is quiet, slowly one way and the other). He is up on
        // his hands and knees again as soon as he goes on.
        private double _stays = double.NaN;
        private void LiesStill(World world, Fighter me)
        {
            if (me.Crawling != true || me.State != "up" || me.Burning != null || Math.Abs(me.Move) > 0.05) { _stays = double.NaN; me.CrawlRest = 0; me.CrawlLooks = 0; return; }
            if (double.IsNaN(_stays)) _stays = world.Time;
            double lain = world.Time - _stays;
            if (lain < 1.5 && world.Time > 2) { me.CrawlRest = 0; return; }
            // (a breath in four seconds, his back a finger's breadth up and down; held, it stands)
            me.CrawlRest = 0.95 + (Breath?.Held == true ? 0 : 0.05 * Math.Sin(world.Time * 2 * Math.PI / 4));
            double looks = 0.55 * Math.Sin(world.Time * 2 * Math.PI / 11) * Math.Sin(world.Time * 2 * Math.PI / 29 + 1), least = 18;
            foreach (StoryMind mind in Minds)
            {
                Fighter man = world.Fighters[mind.Fighter];
                double far = mind.State == "dead" ? 99 : Flat(man, new[] { X(me), Z(me) });
                if (far >= least) continue;
                least = far;
                double to = Math.Atan2(-(Z(man) - Z(me)), X(man) - X(me)) - me.Yaw;
                looks = Math.Max(-1, Math.Min(1, Math.Sin(to) * (Math.Cos(to) < 0 ? 1.4 : 1)));
            }
            me.CrawlLooks += (looks - me.CrawlLooks) * 0.03;
        }

        // What he strikes into a hole with: his blade, of its moves that go down the one his style makes most of; null: he has none in hand (a kick, a stamp: LowStrikeFns' own choice). The choice left to the
        // steepest move alone was a stamp, and a man with a drawn sword kicked at who lay before him.
        private static string Edge(World world, Fighter fighter)
        {
            Hacs.Sim.Engine.Tables t = world.Tables;
            OrderedMap<string, double> own = Arms.StyleOf(t, fighter.Style)?.Attacks;
            string best = null;
            double most = 0;
            if (own != null)
                foreach (KeyValuePair<string, double> move in own) // js-for-of
                    if (move.Value > most && t.Moves.All.TryGetValue(move.Key, out MoveSpec spec) && spec.Path == "blade" && Hacs.Sim.AI.LowStrikeFns.LowMove(t, fighter, move.Key) == move.Key) { best = move.Key; most = move.Value; }
            return best;
        }

        // No place by the hole he comes to straight: by one turn, round the steps or the wall's end (asked again each second; the first turn that does). Null: not by one turn.
        private static double[] Turns(World world, StoryMind mind, Fighter fighter, double x, double z)
        {
            if (mind.Via != null && Flat(fighter, mind.Via) < 0.35) { mind.Via = null; mind.ViaAt = 0; }
            if (world.Time < mind.ViaAt) return mind.Via;
            mind.ViaAt = world.Time + 1;
            mind.Via = null;
            TerrainData terrain = world.Arena.Terrain;
            double feet = Feet(fighter), least = double.PositiveInfinity;
            var mouths = new List<double[]>();
            for (int i = 0; i < 16; i++)
            {
                double turn = i * Math.PI / 8, sx = x + Math.Cos(turn) * TakesFrom, sz = z + Math.Sin(turn) * TakesFrom, floor = Terrain.FloorAt(terrain, sx, sz, feet + 1.4);
                if (!double.IsInfinity(floor) && !Low(world, fighter, sx, sz) && !Terrain.RayBlocked(terrain, new[] { sx, sz }, new[] { x, z }, floor + 0.45, floor + 0.45)) mouths.Add(new[] { sx, sz });
            }
            for (int k = 0; k < 48; k++)
            {
                double turn = k * Math.PI / 8, far = 0.8 * (1 + k / 16), mx = X(fighter) + Math.Cos(turn) * far, mz = Z(fighter) + Math.Sin(turn) * far;
                double floor = Terrain.FloorAt(terrain, mx, mz, feet + 1.1);
                foreach (double[] mouth in mouths)
                {
                    double all = far + Math.Sqrt((mouth[0] - mx) * (mouth[0] - mx) + (mouth[1] - mz) * (mouth[1] - mz));
                    if (all >= least || !Gets(world, fighter, mx, mz) || !Gets(world, mx, mz, floor, mouth[0], mouth[1])) continue;
                    least = all;
                    mind.Via = new[] { mx, mz };
                }
            }
            return mind.Via;
        }

        // He has him, and the man lies where he cannot go in: he stands off at the open side, bends and strikes in under it (the simulation's own low blow, the player's too), and does not push against the roof's edge.
        private void Takes(World world, StoryMind mind, Fighter fighter, Fighter me)
        {
            bool blow = !fighter.LowStrike.IsNullish || fighter.Punch != null || fighter.Finisher != null || fighter.Clinch != null || fighter.Pin != null;
            if (fighter.State != "up" || blow) return;
            double x = X(me), z = Z(me), apart = Flat(fighter, new[] { x, z });
            if (apart > PeersFrom + 1.5 || !Low(world, fighter, x, z)) { if (mind.Takes) { mind.Takes = false; fighter.Driven = false; } return; }
            double[] at = Mouth(world, fighter, x, z, TakesFrom) ?? Turns(world, mind, fighter, x, z);
            if (at == null) { if (mind.Takes) { mind.Takes = false; fighter.Driven = false; } return; }
            mind.Takes = true;
            fighter.Driven = true;
            // (where he stands already, if the blow reaches from there and nothing is between)
            TerrainData ground = world.Arena.Terrain;
            double knee = Terrain.FloorAt(ground, X(fighter), Z(fighter), Feet(fighter) + 0.5) + 0.45;
            bool here = apart < TakesFrom + 0.15 && !Low(world, fighter, X(fighter), Z(fighter)) && !Terrain.RayBlocked(ground, new[] { X(fighter), Z(fighter) }, new[] { x, z }, knee, knee);
            if (!here && Flat(fighter, at) > 0.3) { Go(fighter, at, 1, false); return; }
            Stand(fighter, Math.Atan2(-(z - Z(fighter)), x - X(fighter)));
            // (down, with no strength left to keep him off: he is taken by the foot and dragged out to where there is room to finish it. An estimate: what a man in harness pulls with both hands, 550 N,
            // and no faster than a step back)
            if (me.State == "down" && apart < TakesFrom + 0.5)
            {
                double dx = X(fighter) - x, dz = Z(fighter) - z, far = Math.Max(0.05, Math.Sqrt(dx * dx + dz * dz)), pace = (me.V[P.Pelvis * 3] * dx + me.V[P.Pelvis * 3 + 2] * dz) / far, dt = Math.Max(0, Math.Min(0.05, world.Time - mind.Pulled));
                mind.Pulled = world.Time;
                bool left = Flat(fighter, new[] { me.X[P.LFoot * 3], me.X[P.LFoot * 3 + 2] }) < Flat(fighter, new[] { me.X[P.RFoot * 3], me.X[P.RFoot * 3 + 2] });
                if (pace < 0.8 && dt > 0)
                    world.PendingImpulses.Add(new Impulse { Fighter = me, Shares = new List<double[]> { new double[] { left ? P.LFoot : P.RFoot, 0.4 }, new double[] { left ? P.LKnee : P.RKnee, 0.6 }, new double[] { P.Pelvis, 1 } },
                        Direction = new[] { dx / far, 0.2, dz / far }, ImpulseValue = 550 * dt });
                return;
            }
            mind.Pulled = world.Time;
            if (world.Time < mind.Blow) return;
            // (a blow and its breath: an estimate, the pace of a man who chops into a hole)
            mind.Blow = world.Time + 1.5;
            fighter.Driven = !Hacs.Sim.AI.LowStrikeFns.StartLowStrike(world, fighter, me, Edge(world, fighter));
        }

        // Where he lost him is a place he cannot go into on his feet (under a fallen roof, under a floor): he goes to its open side and bends down to it with his light. False: it is no such place, or not yet near.
        private bool Peers(World world, StoryMind mind, Fighter fighter)
        {
            bool knelt = mind.Kneels;
            mind.Kneels = false;
            double x = mind.Last[0], z = mind.Last[1], apart = Flat(fighter, mind.Last);
            if (apart > 6 || fighter.State != "up" || !Low(world, fighter, x, z)) return false;
            TerrainData terrain = world.Arena.Terrain;
            double yaw = Math.Atan2(-(z - Z(fighter)), x - X(fighter));
            bool Clear(double ax, double az, double floor) => !Terrain.RayBlocked(terrain, new[] { ax, az }, new[] { x, z }, floor + 0.45, floor + 0.45);
            if (apart < PeersFrom && Clear(X(fighter), Z(fighter), Feet(fighter)))
            {
                mind.Kneels = true;
                if (!knelt) Sounds.Make(world, "kneel", fighter, Config.Rummage * 0.6);
                Stand(fighter, yaw + Math.Sin((world.Time - mind.Since) * 1.6) * 0.25);
                return true;
            }
            double[] best = Mouth(world, fighter, x, z, Round);
            if (best == null) return false;
            Go(fighter, best, Config.SearchPace, true);
            return true;
        }

        /// <summary>That man has the player now, however it came (a proof's way to raise him).</summary>
        public void Rise(World world, string id) { StoryMind mind = Of(id); Alarm(world, mind, world.Fighters[mind.Fighter], "raised"); }

        /// <summary>A sleeper is woken by something at `from` ([x, z]) that is not the player's own step: he gets up and goes to look.</summary>
        public void Rouse(World world, StoryMind mind, double[] from, string why)
        {
            if (mind.State != "sleep") return;
            mind.Last = new[] { from[0], from[1] };
            Set(world, mind, world.Fighters[mind.Fighter], "search", why);
        }

        // Getting up from his bed, each stage of it slower than in a fight; up, his weapon by the bed taken up again.
        private void Rises(World world, StoryMind mind, Fighter fighter)
        {
            if (mind.State == "sleep")
            {
                if (mind.RiseStage == null && world.Time > mind.Since + 1.5) { mind.RiseStage = "asleep"; StageBed.Settle(fighter); }
                return;
            }
            if (fighter.State == "up")
            {
                mind.Lies = false;
                mind.RiseStage = null;
                mind.LooksUntil = world.Time + Config.WakeLooks;
                return;
            }
            string stage = fighter.State == "rising" ? fighter.Rise?.Stage : null;
            if (stage == mind.RiseStage) return;
            mind.RiseStage = stage;
            if (stage != null && mind.State != "alert") fighter.Rise.Seconds *= Config.WakeSlow;
        }

        /// <summary>From how high a man in harness steps down at a run and lands on his feet (m), and how often who cannot come down calls out where he sees him (s; both estimates).</summary>
        private const double Leaps = 1.5, CallsEvery = 4;

        // Whether the ground falls away before him, a step ahead on the way to a point, further than he leaps.
        private static bool Brink(World world, Fighter fighter, double[] to)
        {
            double dx = to[0] - X(fighter), dz = to[1] - Z(fighter), far = Math.Sqrt(dx * dx + dz * dz);
            if (world.Arena?.Terrain == null || far < 0.05) return false;
            double feet = Feet(fighter);
            for (int i = 1; i <= 2; i++)
            {
                double floor = Terrain.FloorAt(world.Arena.Terrain, X(fighter) + dx / far * 0.45 * i, Z(fighter) + dz / far * 0.45 * i, feet + 0.5);
                if (!double.IsNaN(floor) && floor < feet - Leaps) return true;
            }
            return false;
        }

        // The chase: while he sees him further off than his weapon reaches he runs, at his body's own run and at a price in breath; within it the fight has him.
        private void Runs(World world, StoryMind mind, Fighter fighter, Fighter me)
        {
            // (from a wall's walk: to its edge and no further. He sees him below, and calls to the others where he is)
            if (Config.LosesBySight && fighter.State == "up" && Feet(fighter) - Feet(me) > Leaps && fighter.Punch == null && fighter.Clinch == null)
            {
                fighter.Driven = true;
                fighter.Walking = false;
                fighter.RunMode = false;
                double[] to = mind.SeenAt > world.Time - 0.6 || mind.Last == null ? new[] { X(me), Z(me) } : mind.Last;
                if (Brink(world, fighter, to)) Stand(fighter, Math.Atan2(-(to[1] - Z(fighter)), to[0] - X(fighter))); else Go(fighter, to, 1, false);
                if (mind.SeenAt > world.Time - 0.6 && world.Time - mind.Called > CallsEvery && NeckHold.CanCry(fighter)) { mind.Called = world.Time; Sounds.Make(world, "shout", fighter, Config.Earshot); Tells(world, mind, fighter); }
                mind.Paid = world.Time;
                return;
            }
            if (fighter.Stamina < Config.ChaseSpent) mind.Spent = true;
            else if (fighter.Stamina >= Config.ChaseRested) mind.Spent = false;
            double apart = Flat(fighter, new[] { X(me), Z(me) }), near = Wounding.ReachOf(fighter) * 1.1;
            bool running = fighter.Driven == true;
            bool run = mind.SeenAt > world.Time - 0.6 && !mind.Spent && fighter.State == "up" && fighter.Crawling != true && fighter.Punch == null && fighter.Clinch == null
                && Math.Abs(Feet(fighter) - Feet(me)) < 3 && apart > (running ? near : near * 1.5);
            if (run)
            {
                fighter.Driven = true;
                fighter.Walking = false;
                fighter.RunMode = true;
                Go(fighter, new[] { X(me), Z(me) }, 1, true);
                fighter.Stamina = Math.Max(0, fighter.Stamina - Config.ChaseBreath * Math.Max(0, world.Time - mind.Paid));
            }
            else if (Config.LosesBySight && mind.Last != null && mind.SeenAt <= world.Time - 0.6 && apart > near && fighter.State == "up" && fighter.Crawling != true && fighter.Punch == null && fighter.Clinch == null)
            {
                // (out of sight: to where he saw or heard him last, and there he looks about)
                fighter.Driven = true;
                fighter.Walking = false;
                if (Flat(fighter, mind.Last) > 1)
                {
                    fighter.RunMode = !mind.Spent;
                    Go(fighter, mind.Last, 1, !mind.Spent);
                }
                else { fighter.RunMode = false; Stand(fighter, fighter.Yaw + Math.Sin((world.Time - mind.SeenAt) * 1.7) * 0.6); }
            }
            else if (running)
            {
                fighter.Driven = false;
                fighter.RunMode = false;
                fighter.GoTo = null;
                fighter.Running = false;
            }
            mind.Paid = world.Time;
        }

 // ---- Who comes along ----------------------------------------------------------------------------------------------------------

        /// <summary>How near a freed man keeps behind the player, from how far he runs, and how long he may be held up before he is found again on the player's way (s).</summary>
        public double KeepsBehind = 1.7, RunsFrom = 6, HeldUp = 5;

        private readonly List<double[]> _trail = new List<double[]>();

        // The player's own way, a point each two thirds of a metre: whoever follows walks where he has walked, round every corner and down every stair.
        private void Trail(World world)
        {
            bool any = false;
            for (int i = 0; i < Minds.Count && !any; i++) any = Minds[i].Follows && Minds[i].State != "dead";
            if (!any) { _trail.Clear(); return; }
            Fighter me = world.Fighters[0];
            if (me.State == "out") return;
            var at = new[] { X(me), Feet(me), Z(me) };
            if (_trail.Count > 0 && Off(_trail[_trail.Count - 1], at) < 0.65) return;
            _trail.Add(at);
            if (_trail.Count > 400) _trail.RemoveAt(0);
        }

        private static double Off(double[] a, double[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));

        private void Follow(World world, StoryMind mind, Fighter fighter)
        {
            Fighter me = world.Fighters[0];
            double apart = Apart(me, fighter);
            if (fighter.State != "up") return;
            if (apart < KeepsBehind || _trail.Count == 0) { mind.StoodAt = null; Stand(fighter, Math.Atan2(-(Z(me) - Z(fighter)), X(me) - X(fighter))); return; }
            // (the nearest point of the way to where he is, and then the next one on)
            var here = new[] { X(fighter), Feet(fighter), Z(fighter) };
            int near = _trail.Count - 1;
            for (int i = _trail.Count - 1; i >= 0; i--) if (Off(_trail[i], here) < Off(_trail[near], here) - 0.05) near = i;
            int next = Math.Min(_trail.Count - 1, Off(_trail[near], here) < 0.55 ? near + 1 : near);
            Go(fighter, new[] { _trail[next][0], _trail[next][2] }, apart > RunsFrom ? 1 : 0.85, apart > RunsFrom);
            // Held up (a ledge he does not step off, a door that fell shut between them): he is found again further along the player's way, when the player does not look at the place.
            if (mind.StoodAt == null || Off(mind.StoodAt, here) > 0.7) { mind.StoodAt = here; mind.StuckSince = world.Time; return; }
            if (world.Time - mind.StuckSince < HeldUp) return;
            int to = _trail.Count - 1;
            while (to > 0 && Off(_trail[to], new[] { X(me), Feet(me), Z(me) }) < 2.2) to--;
            if (to <= near) to = Math.Min(_trail.Count - 1, near + 2);
            double floor = Terrain.FloorAt(world.Arena.Terrain, _trail[to][0], _trail[to][2], _trail[to][1] + 0.5);
            mind.StoodAt = null;
            if (double.IsInfinity(floor) || double.IsNaN(floor)) return;
            Fighters.PlaceOnFloor(fighter, _trail[to][0], _trail[to][2], floor, fighter.Yaw);
            fighter.RootVelocity = new double[] { 0, 0 };
        }

        // He has him: the fight AI takes the man, and those in earshot are told where (the helmet's wearer tells nobody and is told by nobody).
        private void Alarm(World world, StoryMind mind, Fighter fighter, string why)
        {
            Fighter me = world.Fighters[0];
            if (mind.Last == null) mind.Last = new[] { X(me), Z(me) };
            mind.SeenAt = world.Time;
            Set(world, mind, fighter, "alert", why);
            if (Slit(fighter, mind)) return;
            mind.Owes = true;
            Cries(world, mind, fighter);
        }

        // He cries out, and is heard: as soon as he can (the blow in his wind, the hand on his mouth; with his throat cut, never).
        private void Cries(World world, StoryMind mind, Fighter fighter)
        {
            if (!NeckHold.CanCry(fighter)) return;
            mind.Owes = false;
            mind.Cries++;
            if (Config.Screams) Sounds.Make(world, "shout", fighter, Config.Earshot);
            Tells(world, mind, fighter);
        }

        // Another has him by the neck, or he lies senseless of it: his mind is at nothing else. He knows that he is taken, his kicks are heard as steps are, and the cry he owes comes when it can.
        private bool InAHold(World world, StoryMind mind, Fighter fighter, Fighter me)
        {
            if (NeckHold.Senseless(fighter)) return true;
            bool held = NeckHold.Holder(fighter) != null;
            if (NeckHold.Felt(fighter))
            {
                mind.Last = new[] { X(me), Z(me) };
                mind.SeenAt = world.Time;
                if (mind.State != "alert") Alarm(world, mind, fighter, "taken by the neck");
            }
            if (fighter.KickedAt > mind.KickHeard)
            {
                mind.KickHeard = fighter.KickedAt;
                Sound(world, X(fighter), Z(fighter), Feet(fighter), Step(1.4, false, Harness(fighter), fighter, true), "heard a scuffle");
            }
            if (mind.Owes) Cries(world, mind, fighter);
            return held;
        }

        /// <summary>A man of the watch who sees one of his own lie where he stood, out or senseless, and whom nobody has found yet: he cries out, and goes to look.</summary>
        private void Finds(World world, StoryLevel level, StoryMind mind, Fighter fighter)
        {
            if (mind.Kind != "guard" || mind.State == "alert" || mind.State == "sleep" || mind.Lies) return;
            foreach (StoryMind other in Minds)
            {
                if (other == mind || other.Found || other.Kind != "guard" || other.Fighter >= world.Fighters.Count) continue;
                Fighter man = world.Fighters[other.Fighter];
                if (man.Dormant == true || !NeckHold.Senseless(man)) continue;
                double dx = X(man) - X(fighter), dz = Z(man) - Z(fighter), apart = Math.Sqrt(dx * dx + dz * dz);
                if (apart > Config.Range || Math.Abs(Feet(man) - Feet(fighter)) > 4) continue;
                double cone = Slit(fighter, mind) ? Config.HelmetCone : mind.State == "search" ? Config.SearchCone : Config.Cone;
                if (apart > Config.Touch && (Math.Cos(fighter.Yaw) * dx - Math.Sin(fighter.Yaw) * dz) / apart < Math.Cos(cone * Math.PI / 360)) continue;
                if (apart > SightRange(mind, fighter, LitOn(world, level, man), new StorySigns { Low = true }, Own(world, level, mind, fighter))) continue;
                double y = man.X[P.Pelvis * 3 + 1] + 0.1;
                if (Smoked(X(fighter), Z(fighter), X(man), Z(man), y) || Terrain.RayBlocked(world.Arena.Terrain, new[] { X(fighter), Z(fighter) }, new[] { X(man), Z(man) }, Eye(fighter), y)) continue;
                other.Found = true;
                mind.Last = new[] { X(man), Z(man) };
                if (mind.State == "search") mind.Since = world.Time; else Set(world, mind, fighter, "search", "found " + other.Id);
                mind.Owes = true;
                Cries(world, mind, fighter);
                return;
            }
        }

        // Who is in earshot of him hears where the player is; who looks for him already goes by the newest word.
        private void Tells(World world, StoryMind mind, Fighter fighter)
        {
            for (int i = 0; i < Minds.Count; i++)
            {
                StoryMind other = Minds[i];
                bool looks = Config.LosesBySight && other.State == "search";
                if (other == mind || (other.State != "post" && other.State != "patrol" && other.State != "return" && other.State != "sleep" && !looks)) continue;
                Fighter man = world.Fighters[other.Fighter];
                if (man.Dormant == true || man.State == "out" || other.Kind != "guard" || Slit(man, other)) continue;
                double apart = Apart(man, fighter);
                if (apart > Config.Earshot || apart > Config.Earshot * Through(world, fighter, man)) continue;
                other.Last = new[] { mind.Last[0], mind.Last[1] };
                if (looks) { other.Since = world.Time; continue; }
                Set(world, other, man, "search", "told by " + mind.Id);
            }
        }

        private void Set(World world, StoryMind mind, Fighter fighter, string state, string why)
        {
            if (Log.Count >= 200) Log.RemoveAt(0);
            Log.Add(world.Time.ToString("0.00", CultureInfo.InvariantCulture) + " " + mind.Id + " " + mind.State + ">" + state + " " + why);
            // (the chase is over, however it ends: his feet are his own again)
            if (mind.State == "alert" && state != "alert" && fighter.Driven == true)
            {
                fighter.Driven = false;
                fighter.RunMode = false;
                fighter.GoTo = null;
                fighter.Running = false;
            }
            mind.State = state;
            mind.Since = world.Time;
            if (state == "alert" || state == "search") mind.Expected = false;
            if (mind.Lies && state != "sleep" && state != "dead") StageBed.Wake(fighter, state == "alert" ? 0.3 : Config.WakeLies);
            mind.Watch = null;
            mind.Kneels = false;
            mind.Takes = false;
            mind.Paid = world.Time;
            if (Config.Chase) fighter.RunMode = false;
            if (state == "dead") return;
            if (state == "alert")
            {
                // (As the web's awareness gives a man to the fight: no longer driven, his own feet and his own mark.)
                fighter.Driven = false;
                fighter.Walking = false;
                fighter.GoTo = null;
                fighter.Move = 0;
                fighter.Running = false;
                return;
            }
            fighter.Driven = true;
            fighter.Walking = true;
        }

        private static double Struck(Fighter fighter)
        {
            double last = double.NegativeInfinity;
            if (fighter.HitAt != null) for (int i = 0; i < fighter.HitAt.Length; i++) if (fighter.HitAt[i] >= 0) last = Math.Max(last, fighter.HitAt[i]);
            return last;
        }

        public static double Flat(Fighter fighter, double[] to) => Math.Sqrt((X(fighter) - to[0]) * (X(fighter) - to[0]) + (Z(fighter) - to[1]) * (Z(fighter) - to[1]));

        /// <summary>Stand where he is, facing `yaw` (the physics turns a man toward his goTo).</summary>
        internal static void Stand(Fighter fighter, double yaw)
        {
            fighter.GoTo = new[] { X(fighter) + Math.Cos(yaw) * 3, 0, Z(fighter) - Math.Sin(yaw) * 3 };
            fighter.Move = 0;
            fighter.Running = false;
            fighter.Strafe = 0;
            fighter.WalkSpeed = null;
        }

        /// <summary>Head for a point at a share of a full walk, or at a run.</summary>
        internal static void Go(Fighter fighter, double[] to, double pace, bool running)
        {
            fighter.GoTo = new[] { to[0], 0, to[1] };
            fighter.Move = pace;
            fighter.Running = running;
            fighter.Strafe = 0;
            fighter.WalkSpeed = null;
        }

        // ---- Save and load -------------------------------------------------------------------------------------------------------------

        /// <summary>The minds as one line of JSON (a save's `minds`).</summary>
        public string ToJson(World world = null)
        {
            var text = new StringBuilder("[");
            for (int i = 0; i < Minds.Count; i++)
            {
                StoryMind m = Minds[i];
                if (i > 0) text.Append(", ");
                text.Append("{\"id\": ").Append(StoryFacts.Quote(m.Id)).Append(", \"state\": ").Append(StoryFacts.Quote(m.State));
                text.Append(", \"since\": ").Append(Num(m.Since)).Append(", \"leg\": ").Append(m.Leg);
                text.Append(", \"last\": ").Append(m.Last == null ? "null" : "[" + Num(m.Last[0]) + ", " + Num(m.Last[1]) + "]");
                text.Append(", \"seen\": ").Append(double.IsNegativeInfinity(m.SeenAt) ? "null" : Num(m.SeenAt));
                text.Append(", \"hit\": ").Append(double.IsNegativeInfinity(m.HitSeen) ? "null" : Num(m.HitSeen));
                if (m.Expected) text.Append(", \"expected\": true");
                if (m.Owes) text.Append(", \"owes\": true");
                if (m.Found) text.Append(", \"found\": true");
                if (m.Watch != null) text.Append(", \"watch\": ").Append(Num(m.Watch.Value));
                text.Append(", \"next\": ").Append(Num(m.Next)).Append(", \"follows\": ").Append(m.Follows ? "true" : "false");
                if (world != null) text.Append(", \"ease\": ").Append(Num(StageCalm.AtEase(world.Fighters[m.Fighter])));
                text.Append('}');
            }
            foreach (StorySearch search in Searches) text.Append(text.Length > 1 ? ", " : "").Append("{\"id\": \"\", \"search\": ").Append(search.ToJson()).Append('}');
            // The last row is the minds' own: the player's pace as they have it, and where and when they last marked him.
            if (Minds.Count > 0) text.Append(", ");
            text.Append("{\"id\": \"\", \"speed\": ").Append(Num(_speed)).Append(", \"was\": ").Append(_playerWas == null ? "null" : "[" + Num(_playerWas[0]) + ", " + Num(_playerWas[1]) + "]");
            text.Append(", \"at\": ").Append(double.IsNaN(_playerWasAt) ? "null" : Num(_playerWasAt));
            if (!double.IsNegativeInfinity(_crowd)) text.Append(", \"crowd\": ").Append(Num(_crowd));
            text.Append('}');
            return text.Append(']').ToString();
        }

        /// <summary>The minds put back as a save's line holds them (by id), and the men held again (Hold).</summary>
        public void Read(string json, World world)
        {
            DataNode list = Data.ParseJson(json, "story-minds");
            for (int i = 0; i < list.Count; i++)
            {
                DataNode row = list[i];
                if (row.Has("search")) { Searches.Find(s => s.Pair.Id == row["search"]["id"].Text())?.Read(row["search"]); continue; }
                if (row["id"].Text().Length == 0)
                {
                    _speed = row["speed"].Number();
                    _playerWas = row["was"].IsNull ? null : StoryPlace.Numbers(row["was"]);
                    _playerWasAt = row["at"].IsNull ? double.NaN : row["at"].Number();
                    _crowd = row.Has("crowd") ? row["crowd"].Number() : double.NegativeInfinity;
                    continue;
                }
                StoryMind m = Of(row["id"].Text());
                if (m == null) continue;
                m.State = row["state"].Text();
                m.Since = row["since"].Number();
                m.Leg = row["leg"].Int();
                m.Last = row["last"].IsNull ? null : StoryPlace.Numbers(row["last"]);
                m.SeenAt = row["seen"].IsNull ? double.NegativeInfinity : row["seen"].Number();
                m.HitSeen = row["hit"].IsNull ? double.NegativeInfinity : row["hit"].Number();
                m.Next = row["next"].Number();
                m.Expected = row.Has("expected") && row["expected"].Bool();
                m.Owes = row.Has("owes") && row["owes"].Bool();
                m.Found = row.Has("found") && row["found"].Bool();
                m.Watch = row.Has("watch") ? row["watch"].Number() : (double?)null;
                m.Follows = row.Has("follows") && row["follows"].Bool();
                // (what the man himself is doing says whether he has got up)
                m.Lies = m.Lies && m.State != "dead" && world.Fighters[m.Fighter].State != "up";
            }
            Hold(world);
            for (int i = 0; i < list.Count; i++)
            {
                StoryMind m = list[i].Has("ease") ? Of(list[i]["id"].Text()) : null;
                if (m != null) StageCalm.Resume(world.Fighters[m.Fighter], list[i]["ease"].Number());
            }
        }

        private static string Num(double value) => DataWrite.NumberText(value);
    }
}
