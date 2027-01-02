// The story's side of a world: it makes the stage's world from the place's data (Game/Level/Stage.cs CreateStageWorld), binds the engine's
// hooks (Engine/IStage.cs, bound again after every load), and each step keeps the story and the world in step: where the player's body is
// (the area's triggers), who has fallen and where, the doors as the facts have them (a gated link's gate stands open or shut), the minds.
// The simulation knows nothing of this: the host runs `Thinker` as the world's think function, and the fight AI thinks after it.
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Story
{
    /// <summary>The level cast as the stage asks for it (levelmode/presets.js, Content/Levels): the men of a place are of these, or of the body's own presets.</summary>
    public sealed class StoryCast : ILevelPresets
    {
        private readonly Tables _tables;
        private readonly HashSet<string> _keys;

        private readonly StoryPlace _place;

        /// <summary>A man of the place who wears his own clothes or carries his own weapon is cast under this and his id.</summary>
        public const string Own = "man:";

        public StoryCast(Tables tables, StoryPlace place = null)
        {
            _tables = tables;
            _place = place;
            _keys = new HashSet<string>(LevelPresets.Keys());
        }

        public bool Has(string key) => key != null && (_keys.Contains(key) || (key.StartsWith(Own, StringComparison.Ordinal) && Man(key) != null));

        private StoryMan Man(string key) => _place?.Men.Find(m => Own + m.Id == key);

        public BodyInputs Preset(string key)
        {
            StoryMan man = key != null && key.StartsWith(Own, StringComparison.Ordinal) ? Man(key) : null;
            return man == null ? LevelPresets.Preset(_tables, key) : Dressed(Body(_tables, man.Preset), man.Outfit, man.Design, man.Style, man.Name);
        }

        /// <summary>A body by its name: of the level cast, or of the game's own roster (an ashigaru, a samurai).</summary>
        private static BodyInputs Body(Tables tables, string key) =>
            !new HashSet<string>(LevelPresets.Keys()).Contains(key) && tables.Body.Presets.TryGetValue(key, out BodyInputs own) && own != null ? BodyInputsClone.Of(own) : LevelPresets.Preset(tables, key);

        /// <summary>The player's body as the level has him: the preset in his own clothes, name, age and looks.</summary>
        public static BodyInputs Player(Tables tables, StorySettings settings)
        {
            BodyInputs body = Dressed(LevelPresets.Preset(tables, settings.Player), settings.PlayerOutfit, settings.PlayerDesign, null, settings.PlayerName);
            var own = new List<(string, object)>();
            if (settings.PlayerAge != null) own.Add(("age", settings.PlayerAge.Value));
            if (settings.PlayerLook.Count > 0)
            {
                var look = new (string, object)[settings.PlayerLook.Count];
                for (int i = 0; i < look.Length; i++) look[i] = (settings.PlayerLook[i].Key, settings.PlayerLook[i].Value);
                own.Add(("look", BodyLook.JsWith(body.Look, look)));
            }
            return own.Count > 0 ? BodyInputs.JsWith(body, own.ToArray()) : body;
        }

        /// <summary>A body of the cast in clothes of its own (an outfit's kind and design, the tables' outfits) and, where given, with a weapon of its own (a style).</summary>
        public static BodyInputs Dressed(BodyInputs body, string outfit, int design, string style, string name = null)
        {
            // (made with their keys, as a man's record is walked by them for the screen: a field set without its key is not seen there, and he is drawn in the default trunks)
            var worn = new List<(string, object)>();
            if (name != null) worn.Add(("name", name));
            if (outfit != null)
            {
                worn.Add(("outfit", BodyOutfit.JsLiteral(("kind", outfit), ("design", (double)design))));
                worn.Add(("accessories", new string[0]));
            }
            if (style != null) worn.Add(("style", style));
            return BodyInputs.JsWith(BodyInputsClone.Of(body), worn.ToArray());
        }
    }

    public sealed partial class StoryStage : IStage
    {
        public readonly Tables Tables;
        public readonly StoryLevel Level;
        public readonly StoryPlace Place;
        /// <summary>The player's body, as inputs: each world made (the start, a rest, a waking) makes him anew from these.</summary>
        public readonly BodyInputs Player;
        public readonly uint Seed;
        public World World;
        public StoryMinds Minds;
        /// <summary>The men in the sea, and its level now (m, in the place's heights; null where the place has none): the tide's, made at once with a world, crept to in play.</summary>
        public StageWade Wade;
        public double? WaterLevel;

        /// <summary>The sea's surface over a point; null for none there.</summary>
        public double? WaterAt(double x, double y, double z)
        {
            // (still water first: a cistern holds what is in it, not the rooms under it nor the court over it)
            for (int i = 0; i < Place.Pools.Count; i++) if (Place.Pools[i].Holds(x, z, (Place.Pools[i].Y[0] + Place.Pools[i].Y[1]) / 2) && y > Place.Pools[i].Y[0] && y < Place.Pools[i].Y[1] + 1.2) return Place.Pools[i].Y[1];
            return WaterLevel != null && Place.Water.Over(x, z) ? WaterLevel : null;
        }

        // The sea as the clock has it: at once with a new world.
        private void Flood(StoryFacts facts)
        {
            Wade = Place.Water == null && Place.Pools.Count == 0 ? null : new StageWade();
            WaterLevel = Place.Water == null ? (double?)null : Place.Water.Levels[StoryClock.Tide(Level, facts)];
            if (Wade != null) Wade.Raft = Raft;
            _raft = null;
            _cutOff = 0;
            _ebbing = false;
            Minds.Water = WaterAt;
            _wadedAt = World.Time;
        }

        private double _wadedAt, _raftAt, _cutOff;
        private bool _ebbing;

        // A man cut off on a ledge does not wait for ever, nor wonder: after a while the bell goes by and the sea turns, he is told, and he sees the stones come up.
        private void Ebb(StoryRun run, double dt)
        {
            StoryWater water = Place.Water;
            double x = World.Fighters[0].X[P.Pelvis * 3], y = World.Fighters[0].X[P.Pelvis * 3 + 1] - 0.9, z = World.Fighters[0].X[P.Pelvis * 3 + 2], want = water.Levels[StoryClock.Tide(Level, run.Facts)];
            bool on = false;
            for (int i = 0; i < water.Ledges.Count && !on; i++) on = water.Ledges[i].Holds(x, z, y);
            if (WaterLevel <= want + 1e-6 && want <= water.Levels[Level.Tides[0]]) _ebbing = false;
            _cutOff = on && want > water.Levels[Level.Tides[0]] && WaterLevel > want - 1.5 ? _cutOff + dt : 0;
            if (_cutOff < water.After) return;
            _cutOff = 0;
            _ebbing = true;
            StoryClock.Pass(run.Facts, StoryClock.BellsUntil(Level, run.Facts, Level.Tides[0]));
            run.Told.Add(new StoryTold { Type = "say", Word = "say.ebb", Id = "ebb" });
        }

        private TerrainData _raft;

        // The place's ground with the waters' floors for whoever swims (StageWade.Raft): made when somebody first does, and again when the sea has moved a hand's breadth.
        private TerrainData Raft()
        {
            double sea = WaterLevel ?? 0;
            if (_raft != null && Math.Abs(sea - _raftAt) < 0.1) return _raft;
            Def def = Place.ToDef();
            void Floor(StoryBox box, double level) => def.Sections[0].Terrain.Add(new SectionTerrain { Kind = "slab", Id = "raft", At = box.At, Size = box.Size, Yaw = 0, Top = level - StageWadeSpec.Held, Bottom = level - StageWadeSpec.Held - 0.2 });
            if (WaterLevel != null) for (int i = 0; i < Place.Water.Boxes.Count; i++) Floor(Place.Water.Boxes[i], sea);
            for (int i = 0; i < Place.Pools.Count; i++) Floor(Place.Pools[i], Place.Pools[i].Y[1]);
            var states = new OrderedMap<string, string>();
            foreach (StoryDoor door in Place.Doors) states[door.Gate] = World.Stage.Mechanisms[door.Gate];
            _raftAt = sea;
            return _raft = StageFns.StageTerrain(Tables.Config, def, new List<string> { def.Sections[0].Id }, states);
        }

        // A step of it: the level creeps to the tide's, and every man in it is held, tired, wetted or drowned (StageWade).
        private void Wash(StoryRun run)
        {
            StoryFacts facts = run.Facts;
            if (Wade == null) return;
            double dt = Math.Max(0, Math.Min(0.1, World.Time - _wadedAt));
            _wadedAt = World.Time;
            if (WaterLevel != null) Ebb(run, dt);
            if (WaterLevel != null) WaterLevel += Math.Max(-(_ebbing ? Place.Water.Fall : Place.Water.Rise) * dt, Math.Min(Place.Water.Rise * dt, Place.Water.Levels[StoryClock.Tide(Level, facts)] - WaterLevel.Value));
            Wade.Step(World, WaterAt, dt);
        }

        public StoryStage(Tables tables, StoryLevel level, StoryPlace place, BodyInputs player, uint seed = 1)
        {
            Tables = tables;
            Level = level;
            Place = place;
            Player = player;
            Seed = seed;
            List<string> faults = place.Check(level);
            if (faults.Count > 0) throw new FormatException("story place " + place.Id + ": " + string.Join("; ", faults));
        }

        /// <summary>
        /// The world made anew: the player at `at` ([x, floor, z]; null for the place's start), every man at his post, the dead of the facts
        /// lying where they fell, the doors as the facts have them. `turn` varies the world's seed (a rest, a waking), so the same story
        /// replays the same.
        /// </summary>
        public void Make(StoryFacts facts, double[] at, int turn)
        {
            Place.Bell(StoryClock.BellOfDay(Level, facts), facts.Flags);
            Def def = Place.ToDef();
            if (at != null) def.Start.At = at;
            World = StageFns.CreateStageWorld(Tables, def, BodyInputsClone.Of(Player), new StageWorldOptions { Seed = unchecked(Seed + (uint)turn), Awareness = false, Presets = new StoryCast(Tables, Place), HelmetHigh = Hacs.Content.HelmetHeights.Load().Of });
            StageHooks.BindHooks(World, this);
            // (the night's weather is the world's rule, as in a battle: in rain a match goes out and a pan is wet, by the simulation's own chances)
            if (World.Rules != null) World.Rules.Rain = Level.Settings.Rain;
            Minds = StoryMinds.Make(Level, Place, World);
            Minds.SetSearches(World, (int)(Seed % 1000) + facts.Deaths, at == null ? null : facts.Fire);
            Minds.Sounds.Begin(World, Place, unchecked(Seed + (uint)turn));
            if (at == null) Place.Opening?.Begin(World, Level.Settings.Players.Find(p => facts.Flags.Contains(p.Flag)), facts.Deaths > 0); else Place.Opening?.Skip();
            if (at == null && Place.StartLow)
            {
                World.Fighters[0].CrawlChosen = true;
                Hacs.Sim.Physics.IntentFns.StartCrawl(World, World.Fighters[0], "lies on the floor", keep: true);
            }
            // (who wakes where he cannot stand, in a cellar or under a floor, wakes lying: put there on his feet, he was pushed out by what hangs over him, metres from his place, among the men)
            else if (at != null && Low(World, World.Fighters[0]))
            {
                // (laid on his side first, his whole length under it: from his feet his head and shoulders began in the ceiling and came out above it)
                Fighter me = World.Fighters[0];
                if (me.Weapon?.Held != true && me.OffWeapon?.Held != true)
                {
                    StageBed.Lay(World, me, at, new[] { -Math.Cos(me.Yaw), Math.Sin(me.Yaw) }, 1);
                    me.State = "up";
                    me.MotorScale = 1;
                    me.DownTimer = 0;
                    me.TriedRise = false;
                    me.StillFor = 0;
                }
                me.CrawlChosen = true;
                Hacs.Sim.Physics.IntentFns.StartCrawl(World, me, "wakes under a low roof", keep: true);
            }
            Flood(facts);
            LayDead(facts);
            LaySleepers();
            Dress(facts);
            // (steel put up stays up through a rest: StoryGame.Tick keeps the mark by the man)
            if (facts.Marks.Contains("steel_up")) SimStep.WalkMode(World, World.Fighters[0], true);
            Freed(facts);
            KeepDoors(facts);
        }

        // Whether there is no room over a man where he is to stand up in (Roots asks it of one who is down).
        private static bool Low(World world, Fighter man)
        {
            bool? was = man.Crawling;
            man.Crawling = true;
            bool low = Hacs.Sim.Physics.Roots.LowOver(world, man);
            man.Crawling = was;
            return low;
        }

        /// <summary>The world of a save put back: loaded, its hooks bound again, the minds as the save has them.</summary>
        public void Load(StorySave save, StoryFacts facts)
        {
            Place.Bell(StoryClock.BellOfDay(Level, facts), facts.Flags);
            World = save.LoadWorld(new SnapshotCodec(Tables)) ?? throw new FormatException("the save holds no world");
            // (a loaded world is bare of what its options gave it: the helmets' measured size again, as the unsaved stage has it)
            World.GiveHeadPieces(HelmetHeights.Load().Of, true);
            // (what each man wears is made of his clothes as it was when he was: the snapshot has the page's body, which knows no kit of ours)
            foreach (Fighter man in World.Fighters) man.Body.WornBuild = Bodies.WornBuildOf(Tables, World.Memo, man.Body.Inputs);
            StageHooks.BindHooks(World, this);
            // (the night's weather is the world's rule, as in a battle: in rain a match goes out and a pan is wet, by the simulation's own chances)
            if (World.Rules != null) World.Rules.Rain = Level.Settings.Rain;
            Minds = StoryMinds.Make(Level, Place, World);
            Minds.SetSearches(World, (int)(Seed % 1000) + facts.Deaths, null);
            Minds.Sounds.Begin(World, Place, Seed);
            // (a save of the very first moment has the beginning still before it: the flight, the black)
            if (World.Time < 0.5 && facts.Fire == null) Place.Opening?.Begin(World, Level.Settings.Players.Find(p => facts.Flags.Contains(p.Flag)), facts.Deaths > 0);
            else Place.Opening?.Skip();
            if (save.Minds != null) Minds.Read(save.Minds, World);
            Flood(facts);
            KeepDoors(facts);
        }

        /// <summary>
        /// The world as a save holds it: the snapshot codec's record of the world with what of its engine outlives a step, so that a world
        /// loaded goes on as the one saved would have.
        /// </summary>
        public string WorldJson()
        {
            // (The night's own air in the save, not that of the warm place he is in now.)
            double air = World.Climate?.Air ?? 0;
            if (World.Climate != null && !double.IsNaN(_night)) World.Climate.Air = _night;
            string json = new SnapshotCodec(Tables).SaveProbe(World, Lifetime.Carried).ToJson();
            if (World.Climate != null) World.Climate.Air = air;
            return json;
        }

        /// <summary>The fighter of a man of the place; null for no such man.</summary>
        public Fighter Man(string id)
        {
            int index = Place.Men.FindIndex(m => m.Id == id);
            return index < 0 ? null : World.Fighters[index + 1];
        }

        // Who sleeps lies on his bed from the start, his head behind him as he faces: some on the back, some on a side, by their order.
        private void LaySleepers()
        {
            for (int i = 0; i < Place.Men.Count; i++)
            {
                StoryMan man = Place.Men[i];
                if (man.LiesDead)
                {
                    // (as the sea left him: on his face, and nothing of him wakes)
                    StageBed.Lay(World, World.Fighters[i + 1], man.Post, new[] { -Math.Cos(man.Facing), Math.Sin(man.Facing) }, 1);
                    World.Fighters[i + 1].State = "out";
                    continue;
                }
                if (!man.Sleeps || Minds.Minds[i].State != "sleep") continue;
                StageBed.Lay(World, World.Fighters[i + 1], man.Post, new[] { -Math.Cos(man.Facing), Math.Sin(man.Facing) }, new[] { 0, 1, -1 }[i % 3]);
            }
        }

        // The dead of the facts lie where they fell (where a world knew it; else at their posts): out, and no mind's any more.
        private void LayDead(StoryFacts facts)
        {
            foreach (string id in facts.Dead)
            {
                Fighter fighter = Man(id);
                if (fighter == null) continue;
                // (where he fell; but one who fell where nobody comes, off the rock or under the tide, is found at his post: what he carried is not lost to the story)
                if (facts.Fell.TryGetValue(id, out double[] at) && Reached(at)) Fighters.PlaceOnFloor(fighter, at[0], at[2], at[1], fighter.Yaw);
                fighter.State = "out";
                StoryMind mind = Minds.Of(id);
                if (mind != null) mind.State = "dead";
            }
        }

        /// <summary>Whether a man who fell at this point [x, y, z] can be come to: in an area, and not under the water at its lowest (a place with water and no tide listed has no lowest: he is where he fell).</summary>
        public bool Reached(double[] at) =>
            Place.AreaAt(at[0], at[2], at[1]) != null && (Place.Water == null || Level.Tides.Count == 0 || !Place.Water.Levels.ContainsKey(Level.Tides[0]) || !Place.Water.Over(at[0], at[2]) || Place.Water.Levels[Level.Tides[0]] - at[1] < 0.8);

        /// <summary>Every door's gate as the facts have its link: open where the way stands open (StoryRules.StandsOpen), else shut.</summary>
        public void KeepDoors(StoryFacts facts)
        {
            for (int i = 0; i < Place.Doors.Count; i++)
            {
                StoryDoor door = Place.Doors[i];
                StoryLink link = Level.Links.Find(l => l.Key == door.Link);
                string want = StoryRules.StandsOpen(Level, link, facts) ? "open" : "closed";
                if (World.Stage.Mechanisms[door.Gate] == want) continue;
                StageFns.SetMechanism(World, door.Gate, want, true);
                // (the swimmers' ground has the doors in it too)
                _raft = null;
            }
        }

        /// <summary>The fire's spot in that area, [x, floor, z] a step off it; null for none.</summary>
        public double[] FireAt(string area)
        {
            StorySpot spot = Place.Spots.Find(s => s.Kind == "rest" && s.Id == area);
            if (spot == null) return null;
            double x = spot.At[0] + 1.0, z = spot.At[1];
            // (under a roof the floor is the area's own, not the roof's top)
            double under = spot.Y != null ? spot.Y.Value + 1 : double.PositiveInfinity;
            if (spot.Y == null && Place.Regions.TryGetValue(area, out List<StoryBox> boxes))
                foreach (StoryBox box in boxes) if (box.Y != null && box.Holds(x, z, (box.Y[0] + box.Y[1]) / 2)) under = Math.Min(under, box.Y[1]);
            return new[] { x, Terrain.FloorAt(World.Arena.Terrain, x, z, under), z };
        }

        /// <summary>Whether the move is at the player's hand: he stands within reach of its spot (a door's: on the side he is on). Waiting needs none.</summary>
        public bool AtHand(StoryFacts facts, StoryMove move)
        {
            if (move.Kind == StoryMoveKind.Wait) return true;
            // (what a man carries, and what is done to a man, is at him: OnAMan)
            if (move.Kind == StoryMoveKind.Take && Level.Items.Find(i => i.Id == move.Id)?.Carrier != null) return false;
            if (move.Kind == StoryMoveKind.Act && Level.Actions.Find(a => a.Id == move.Id)?.Of != null) return false;
            string kind = move.Kind == StoryMoveKind.Leave ? "leave" : move.Kind == StoryMoveKind.Look ? "look" : move.Kind == StoryMoveKind.Take ? "take" : move.Kind == StoryMoveKind.Act ? "act" : move.Kind == StoryMoveKind.Rest ? "rest" : "open";
            string id = move.Kind == StoryMoveKind.Walk ? move.Link.Key : move.Id;
            Fighter me = World.Fighters[0];
            double x = me.X[P.Pelvis * 3], z = me.X[P.Pelvis * 3 + 2];
            for (int i = 0; i < Place.Spots.Count; i++)
            {
                StorySpot spot = Place.Spots[i];
                if (spot.Kind != kind || (move.Kind != StoryMoveKind.Leave && spot.Id != id) || (spot.Area != null && spot.Area != facts.Area)) continue;
                if ((x - spot.At[0]) * (x - spot.At[0]) + (z - spot.At[1]) * (z - spot.At[1]) <= spot.Reach * spot.Reach) return true;
            }
            return false;
        }

        /// <summary>
        /// A deed done makes its noise (the spot's `loud`, m): less done slowly (the player in his walk or crawling: minds.slow_deed), less in rain and surf as a
        /// step's is; the watch in hearing goes to look.
        /// </summary>
        /// <summary>The player holds the quiet step now (the screen says: StoryWire.Quiet).</summary>
        public bool Quiet;

        public void Sounded(string deed)
        {
            StorySpot spot = Place.Spots.Find(s => s.Kind == "act" && s.Id == deed);
            if (spot == null) return;
            if (spot.Rings != null) Minds.Moved(World, spot.Rings[0], spot.Rings[1], spot.Rings[2], spot.At, "the " + deed + " moved something");
            if (spot.Loud <= 0) return;
            Fighter me = World.Fighters[0];
            bool slow = Quiet || me.Walking == true || me.Crawling == true;
            Minds.Sound(World, spot.At[0], spot.At[1], me.X[P.Pelvis * 3 + 1] - 0.9, spot.Loud * (slow ? Minds.Config.SlowDeed : 1) * Minds.Hush(me), "heard the " + deed);
        }

        // The air he is in: the night's, or a warm place's (the simulation has one air for the whole world, and the player's is the one that matters here: the watch is dressed for it and moves).
        private double _night = double.NaN;

        private void Warm(Fighter me)
        {
            if (Place.Warm.Count == 0 || World.Climate == null) return;
            if (double.IsNaN(_night) || !ReferenceEquals(_climate, World.Climate))
            {
                if (double.IsNaN(_night)) _night = World.Climate.Air;
                World.Climate = _climate = new Climate { Air = _night, Humidity = World.Climate.Humidity };
            }
            double air = _night, x = me.X[P.Pelvis * 3], z = me.X[P.Pelvis * 3 + 2], y = me.X[P.Pelvis * 3 + 1];
            for (int i = 0; i < Place.Warm.Count; i++) if (Place.Warm[i].Key.Holds(x, z, y)) air = Math.Max(air, Place.Warm[i].Value);
            World.Climate.Air = air;
        }

        private Climate _climate;

        /// <summary>The story's step, once a step of the simulation: the stage kept up, the body's area, the fallen, the doors, the minds.</summary>
        public void Step(StoryRun run)
        {
            StageFns.UpdateStage(World);
            StoryFacts facts = run.Facts;
            Wash(run);
            Fighter me = World.Fighters[0];
            if (me.State == "out") run.Down = true;
            else
            {
                string area = Place.AreaAt(me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2], me.X[P.Pelvis * 3 + 1] - 0.9);
                if (area != null) run.Entered(area);
            }
            for (int i = 0; i < Place.Men.Count; i++)
            {
                Fighter fighter = World.Fighters[i + 1];
                StoryMan man = Place.Men[i];
                if (fighter.State != "out" || man.LiesDead || !facts.Dead.Add(man.Id)) continue;
                double x = fighter.X[P.Pelvis * 3], z = fighter.X[P.Pelvis * 3 + 2];
                double floor = Terrain.FloorAt(World.Arena.Terrain, x, z, fighter.X[P.Pelvis * 3 + 1] + 0.5);
                if (!double.IsInfinity(floor) && !double.IsNaN(floor)) facts.Fell[man.Id] = new[] { x, floor, z };
                if (man.Kind == "servant") facts.Marks.Add("serves." + man.Id);
                if (man.Kind == "guard" && (fighter.LastHitBy == 0 || fighter.LastWoundedBy == 0)) facts.Marks.Add("killed." + man.Id);
                StoryRules.Fallen(Level, facts, man.Id, fighter.LastHitBy == 0 || fighter.LastWoundedBy == 0, run.Told);
            }
            LetIn(facts);
            KeepDoors(facts);
            Warm(me);
            Place.Opening?.Step(World, Minds);
            TellShut(run);
            Minds.Update(World, Level, Place, facts);
        }

        /// <summary>The world's think function: the story's step, then the fight AI's (`fight`), which leaves the men the minds hold alone.</summary>
        public Think Thinker(StoryRun run, Think fight) => (world, dt) =>
        {
            if (!ReferenceEquals(world, World)) throw new InvalidOperationException("the story's stage is asked to think for a world that is not its own");
            Step(run);
            fight?.Invoke(world, dt);
        };

        // ---- The engine's hooks (Engine/IStage.cs). A first cut: nobody routs off the stage, nobody is a follower, the powder is the world's. ----

        bool IStage.Rout(World world, Fighter fighter, Fighter opponent) => false;

        double[] IStage.Escape(World world, Fighter fighter, Fighter opponent) => null;

        bool IStage.HasMayTarget(World world, Fighter fighter) => false;

        bool IStage.MayTarget(World world, Fighter fighter, Fighter other) => true;

        // Powder that has been under the sea does not burn: every pull is a click till the night is made anew. (Any other man's gun is the world's, by rain and cover.)
        CfgWorldDamp IStage.Damp(World world, Fighter fighter) => Wade != null && Wade.Wet.Contains(fighter.Id) ? Drowned() : null;

        private CfgWorldDamp _drowned;

        private CfgWorldDamp Drowned()
        {
            if (_drowned != null) return _drowned;
            CfgWorldDamp dry = Tables.Config.World.Damp;
            return _drowned = new CfgWorldDamp { Misfire = 1, MisfireKinds = new CfgWorldDampMisfireKinds { Click = 1, Puff = 0, Reprime = 0 }, PrimeSeconds = dry.PrimeSeconds, HangFire = 0, HangMin = dry.HangMin, HangMax = dry.HangMax };
        }

        // Under a floor or a vault the rain does not reach a man: his gun fails as it does dry (the place's covered boxes, where he stands at the pull).
        bool IStage.Covered(World world, Fighter fighter) =>
            Place.CoveredAt(fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2], fighter.X[P.Pelvis * 3 + 1]);

        double? IStage.WaterUnder(World world, double x, double y, double z) => WaterAt(x, y, z) is double level && level > y ? level - y : (double?)null;
    }
}
