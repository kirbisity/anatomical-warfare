// The story as the game's host plays it (the simulation's seam Game/Host/StageGame.cs): a start that names a stage `{ "story": id, "save":
// text or null }` begins a run or loads one; the stage's step is the host's stage thinking; the player's context press and his death are
// taken once a tick; a rest and a waking ask for the bout again, made round the fire. What the screen shows goes out through StoryWire, one
// thread to another, as the tutorial's card does.
using System;
using System.Collections.Generic;
using System.Threading;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Story
{
    /// <summary>What the screen shows of a story now. Made anew each tick; never changed after.</summary>
    public sealed class StoryView
    {
        public string Story;
        /// <summary>The area the player is in (its word is "area." + this).</summary>
        public string Area;
        /// <summary>The one thing the player can do where he stands, as word keys to say in a row ("act.take", "item.key"); null for nothing.</summary>
        public string[] Prompt;
        /// <summary>What was told, oldest first, each numbered from 1 as it was told (the screen shows what it has not yet).</summary>
        public StoryTold[] Told;
        public int ToldFrom;
        public int Bell, Bells;
        /// <summary>The sea's surface now (m, in the place's heights); null where the place has no sea a man can go into.</summary>
        public double? WaterLevel;
        public string Tide;
        /// <summary>The player is down (he wakes at the last fire shortly), and how many times he has died.</summary>
        public bool Down;
        /// <summary>He is on his hands and knees, or lies.</summary>
        public bool Low;
        /// <summary>He has stood for two seconds before something he must creep under (StoryMinds.Stooped).</summary>
        public bool TooLow;
        /// <summary>Down: what killed him ("cold", "blade", "struck", "river", "fall", "fire"), for the words say.death.CAUSE; null: not known.</summary>
        public string Cause;
        public int Deaths;
        /// <summary>His steel is drawn (false: put up, his hands free), and what he carries (items' ids; their words are "item." + each).</summary>
        public bool Steel;
        /// <summary>He has a weapon in a hand, drawn or put up (false: bare hands; the same test as a stage's for who can guard, StoryStage).</summary>
        public bool Armed;
        /// <summary>The word for what his hands hold (the HUD has it in both languages): steel drawn, steel put up, or none at all.</summary>
        public string SteelWord => !Armed ? "story.steelNone" : Steel ? "story.steelDrawn" : "story.steelUp";
        public string[] Held;
        /// <summary>The ending reached (its word is "end." + this), or null.</summary>
        public string Ended;
        /// <summary>The steps of the watch he hears now, the nearest first (a man coming over bones is heard from further).</summary>
        public StoryStep[] Steps;
        /// <summary>What he hears now that is no step (talk, mats, a spear in straw; a beam, a shutter), the nearest first, each with its number.</summary>
        public StorySound[] Sounds;
        /// <summary>His breath: what he has left to hold it with (1 to 0; null: the level has no breath), whether he holds it, how far it is heard, how spent and how cold he is.</summary>
        public double? Air;
        public bool Holding;
        public double BreathReach, Spent, Chill;
        /// <summary>How far off the nearest man of the watch is who is awake (m, infinite for none): for his heart alone, nothing shows it.</summary>
        public double Nearest = double.PositiveInfinity;
        /// <summary>How black the screen is by the story's beginning (1 to 0), and the one who runs through the streets screaming, where there is one now (heard only).</summary>
        public double Dark;
        public StoryCry Cry;
        /// <summary>Who can be played, where nobody has been chosen yet (their ids: a card asks, the bout stands still behind it); null: chosen, or no choice. And who is played.</summary>
        public string[] Choose;
        public string Who;
        /// <summary>His own step, by the same rule (null while he is still): how far it carries is what he gives away.</summary>
        public StoryStep Own;
        /// <summary>The surf at the player's ear (1 on the strand, 0 on the top of the rock), and whether he stands under a roof: what the screen's sea and rain should sound like, by the rule the watch's ears go by.</summary>
        public double Surf;
        public bool Roofed;
        /// <summary>The men (fighters' numbers) the player has in sight now: a clear line and near enough for the night.</summary>
        public int[] Seen;
        /// <summary>Somebody of the watch is after him now.</summary>
        public bool Hunted;
        /// <summary>The last save's text and its number (it rises with every save): the screen keeps the newest.</summary>
        public string Save;
        public int Saves;
        /// <summary>The answer to StoryWire.RequestLeft: the night as it stands, to be kept in place of the last fire's save (null: not now, somebody is after him); and how many times it was asked for when this was made.</summary>
        public string Left;
        public int LeftAsked;
        /// <summary>The ending's card, line by line (word keys; "{n}" in a line is how many times he fell); null before it.</summary>
        public string[] Card;
        /// <summary>The night continued was saved before the place changed: he is at his last fire, and is told so once ("say.older_night").</summary>
        public bool Remade;
        /// <summary>A night was kept and could not be read: this one begins anew, and he is told so once ("story.lost").</summary>
        public bool Lost;
        /// <summary>What he has looked at and read (their names are "look." + each + ".name", their texts "look." + each), for the pause.</summary>
        public string[] Found;
        /// <summary>Where the player's head is [x, y, z] (the ear's place); the men asleep within hearing [x, y, z, whose]; the man a deed waits for (bound, alive, not yet freed) [x, y, z], or null.</summary>
        public double[] Ear;
        public double[][] Asleep;
        /// <summary>The men whose work is heard now: their hands [x, y, z, whose].</summary>
        public double[][] Working;
        public double[] Bound;
        /// <summary>How many bouts this story has begun (a rest or a waking begins one): the screen fades over the change.</summary>
        public int Bouts;
        /// <summary>Why the last bout began: "begin", "rest", "wake", or "clothes" (the same world shown anew: somebody in it is dressed otherwise now).</summary>
        public string Why;
        /// <summary>The light on the player, 0 to 1, as the watch's eyes have it.</summary>
        public double Lit;
        /// <summary>The doors standing open now (their links' keys): the screen draws the others shut.</summary>
        public string[] Open;
        /// <summary>The lanterns and torches the watch carries now: [x, y, z, reach, lit, 1 a torch or 0] each, in the simulation's space.</summary>
        public double[][] Lanterns;
        /// <summary>The answer to the wire's question (StoryWire.Ask): the point asked of, and who would see the player there (null: nobody).</summary>
        public double[] AskedAt;
        public string Asked;
    }

    /// <summary>The story's card and the player's presses, between the host's thread and the screen's.</summary>
    public sealed class StoryWire
    {
        private StoryView _current;
        private int _acts, _lefts;
        private double[] _ask;

        /// <summary>A question for the host's thread (the proof's): would the watch see the player at this point [x, z] now? null: none. Answered in the next card (AskedAt, Asked).</summary>
        public double[] Ask { get => Volatile.Read(ref _ask); set => Volatile.Write(ref _ask, value); }

        public StoryView Current => Volatile.Read(ref _current);

        public void Publish(StoryView view) => Volatile.Write(ref _current, view);

        /// <summary>The quiet step is held (the screen writes it each frame).</summary>
        public volatile bool Quiet;
        /// <summary>The player holds his breath now.</summary>
        public volatile bool Hold;

        /// <summary>Who is to be played (StoryView.Choose's): the night begins anew as him.</summary>
        public void RequestWho(string id) => Volatile.Write(ref _who, id);
        private string _who;
        public string TakeWho() => Interlocked.Exchange(ref _who, null);

        /// <summary>(a proof's stills only) The player stood on his feet at [x, z, floor, yaw], the opening skipped: for a place there is no proven way to.</summary>
        public void RequestPut(double[] at) => Volatile.Write(ref _put, at);
        private double[] _put;
        public double[] TakePut() => Interlocked.Exchange(ref _put, null);

        private int _steel;
        /// <summary>The player asks to put his steel up, or to draw it (a press of the screen's; the walk key does the same in the fight's own way).</summary>
        public void RequestSteel() => Interlocked.Increment(ref _steel);
        public int TakeSteel() => Interlocked.Exchange(ref _steel, 0);

        /// <summary>
        /// The player's context press. Short, the deed is done at once; held (<paramref name="quiet"/>), slowly and quietly (minds.slow_deed), on a pad as on the keys.
        /// </summary>
        public void RequestAct(bool quiet = false) { if (quiet) Interlocked.Increment(ref _quietActs); else Interlocked.Increment(ref _acts); }
        private int _quietActs;
        public int TakeQuietActs() => Interlocked.Exchange(ref _quietActs, 0);
        /// <summary>How far the held press has come (0: none, 1: done): the hand at its work, for whoever draws the man.</summary>
        public volatile float Working;

        /// <summary>The player is leaving the game: the night as it stands is asked for. The next card has it (StoryView.Left, and LeftAsked risen), or null where it is not kept now.</summary>
        public void RequestLeft() => Interlocked.Increment(ref _lefts);

        public int LeftsAsked => Volatile.Read(ref _lefts);

        /// <summary>Presses since the last call (the host's thread takes them).</summary>
        public int TakeActs() => Interlocked.Exchange(ref _acts, 0);
    }

    public sealed class StoryGame : IStageGame
    {
        /// <summary>Seconds the player lies before he wakes at the fire.</summary>
        public double? WakeAfter;

        private readonly Tables _tables;
        private readonly DataFolder _content;
        private readonly StoryWire _link;
        private StoryRun _run;
        private bool _again;
        private bool _lost;
        private double _down;
        private int _saves, _bouts;
        private string _saved, _why = "begin", _left;
        private int _leftAsked;

        public StoryGame(Tables tables, DataFolder content, StoryWire link)
        {
            _tables = tables ?? throw new ArgumentNullException(nameof(tables));
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _link = link ?? throw new ArgumentNullException(nameof(link));
        }

        /// <summary>The run now (the host's thread's; tests read it).</summary>
        public StoryRun Run => _run;

        public StageBout Start(DataNode stage, double seed)
        {
            if (!_again || _run == null)
            {
                string id = stage["story"].Text();
                StoryLevel level = StoryLevel.Load(_content, id);
                StoryPlace place = StoryPlace.Load(_content, id);
                // (who is played: chosen on the card, or the save's own; else the first, till a card has asked)
                StoryPerson person = Person(level, stage);
                _chosen = level.Settings.Players.Count == 0 || person != null;
                if (person != null) level.Settings.Player = person.Preset;
                var world = new StoryStage(_tables, level, place, StoryCast.Player(_tables, level.Settings), (uint)Math.Max(1, Math.Min(seed, uint.MaxValue)));
                string save = stage.Has("save") && !stage["save"].IsNull ? stage["save"].Text() : null;
                _lost = false;
                if (save == null) _run = StoryRun.Begin(level, world, person?.Id);
                else
                {
                    // (a save that does not load never ends the story: the night begins anew on a stage of its own, and the screen says so)
                    try { _run = StoryRun.Load(level, save, world); }
                    catch (Exception e) when (!(e is OutOfMemoryException))
                    {
                        _lost = true;
                        world = new StoryStage(_tables, level, place, StoryCast.Player(_tables, level.Settings), (uint)Math.Max(1, Math.Min(seed, uint.MaxValue)));
                        _run = StoryRun.Begin(level, world, person?.Id);
                    }
                }
                // (a proof's "from": the night begun this many seconds in, the player lying as he woke, so that a still can be taken of an hour of it without
                // waiting for that hour. The same steps the game would have taken, taken at once; not a save, and no game asks it)
                double from = stage.Has("from") && !stage["from"].IsNull ? stage["from"].Number() : 0;
                if (from > 0 && save == null && _chosen)
                {
                    StoryRun begun = _run;
                    Hacs.Sim.Engine.Sim.Advance(world.World, from, (w, dt) => begun.Stage.Step(begun));
                }
                _asked = null;
                _link.TakeActs();
                _link.TakeSteel();
                // (what was asked of the night before this one is not asked of this)
                _leftAsked = _link.LeftsAsked;
                _left = null;
                _saved = null;
                _why = "begin";
            }
            _again = false;
            _down = 0;
            _bouts += 1;
            StoryRun run = _run;
            Publish();
            return new StageBout
            {
                World = run.Stage.World, Title = run.Level.Title ?? run.Level.Id, Key = "story-" + run.Level.Id, Place = run.Level.Settings.Place ?? run.Level.Id, Player = 0,
                HalfX = Reach(run.Stage.Place, 0), HalfZ = Reach(run.Stage.Place, 1),
                Think = (world, dt) => { if (ReferenceEquals(world, run.Stage.World)) run.Stage.Step(run); },
                Tick = Tick,
            };
        }

        private bool _chosen = true;
        private string _asked;

        private StoryPerson Person(StoryLevel level, DataNode stage)
        {
            if (level.Settings.Players.Count == 0) return null;
            if (stage.Has("save") && !stage["save"].IsNull)
            {
                // (a save that does not read names nobody: the night begins anew, Start)
                try
                {
                    StoryFacts facts = StorySave.Of(StoryRun.Now(stage["save"].Text(), out _)).Facts;
                    return level.Settings.Players.Find(p => facts.Flags.Contains(p.Flag));
                }
                catch (Exception e) when (!(e is OutOfMemoryException)) { }
            }
            string who = _asked ?? (stage.Has("who") && !stage["who"].IsNull ? stage["who"].Text() : null);
            return level.Settings.Players.Find(p => p.Id == who);
        }

        // How far the place's ground reaches from the world's middle along x (0) or z (1): the floor the picture is drawn for.
        private static double Reach(StoryPlace place, int axis)
        {
            double far = 10;
            foreach (SectionTerrain solid in place.Ground)
            {
                if (solid.At == null || solid.Size == null) continue;
                far = Math.Max(far, Math.Abs(solid.At[axis]) + solid.Size[axis] / 2);
            }
            return Math.Ceiling(far + 5);
        }

        // Once a tick, after its steps: the player's presses, his death, the card.
        private bool Tick(double seconds)
        {
            StoryRun run = _run;
            if (run.Stage != null)
            {
                run.Stage.Quiet = _link.Quiet;
                run.Stage.Minds.HoldsBreath = _link.Hold;
                // Steel put up is the simulation's walk: weapon carried, nothing guarded (a blow asked draws it again, as in any fight). The mark the
                // minds' rules read ("steel_up") follows the man, whoever changed it: this press, the walk key, a blow.
                var man = run.Stage.World.Fighters[0];
                if ((_link.TakeSteel() & 1) == 1 && run.Ended == null && !run.Down) Hacs.Game.SimStep.WalkMode(run.Stage.World, man, man.Walking != true);
                if (man.Walking == true) run.Facts.Marks.Add("steel_up"); else run.Facts.Marks.Remove("steel_up");
            }
            // Nobody chosen yet: the card's answer makes the night anew as him.
            string who = _link.TakeWho();
            if (!_chosen)
            {
                if (who == null || run.Level.Settings.Players.Find(p => p.Id == who) == null) { Publish(); return false; }
                _asked = who;
                _run = null;
                return _again = true;
            }
            double[] put = _link.TakePut();
            if (put != null && run.Stage != null)
            {
                run.Stage.Place.Opening?.Skip();
                Hacs.Sim.Engine.Fighter him = run.Stage.World.Fighters[0];
                Hacs.Sim.Physics.Fighters.PlaceOnFloor(him, put[0], put[1], put[2], put[3]);
                // (on his feet once he is there: under a low floor there is no getting up)
                him.CrawlChosen = false;
                if (him.Crawling == true) Hacs.Game.Control.ControlFns.PlayerCrawl(run.Stage.World, him, false);
            }
            int quiet = _link.TakeQuietActs();
            int acts = _link.TakeActs() + quiet;
            if (run.Ended == null && !run.Down)
                for (int i = 0; i < acts && !_again; i++)
                {
                    StoryMove move = Hand(run);
                    if (move == null) break;
                    bool held = run.Stage != null && run.Stage.Quiet;
                    if (run.Stage != null && i < quiet) run.Stage.Quiet = true;
                    run.Do(move);
                    if (run.Stage != null) run.Stage.Quiet = held;
                    if (move.Kind == StoryMoveKind.Rest) { _again = true; _why = "rest"; }
                    if (run.Redrawn) { run.Redrawn = false; _again = true; _why = "clothes"; }
                }
            if (run.Down && run.Ended == null)
            {
                _down += seconds;
                // (a story that tells his end on the dark screen gives it the time to be read)
                if (_down >= (WakeAfter ?? (run.Stage?.Place.Opening != null ? 5.5 : 3.5)))
                {
                    run.Die();
                    _again = true;
                    _why = "wake";
                }
            }
            Publish();
            return _again;
        }

        // The one thing at the player's hand. (Waiting is no press of his in a world: the bell moves when he rests.)
        private static StoryMove Hand(StoryRun run)
        {
            StoryMove move = run.Context();
            return move == null || move.Kind == StoryMoveKind.Wait ? null : move;
        }

        private void Publish()
        {
            StoryRun run = _run;
            if (run.LastSave != _saved) { _saved = run.LastSave; _saves += 1; }
            StoryMove move = run.Ended != null || run.Down ? null : Hand(run);
            string[] prompt = null;
            if (move != null)
                prompt = move.Kind == StoryMoveKind.Take ? new[] { move.Word, "item." + move.Id }
                    : move.Kind == StoryMoveKind.Walk ? move.Link.Hidden ? new[] { move.Word } : new[] { move.Word, "area." + move.Id }
                    : move.Kind == StoryMoveKind.Look ? new[] { run.Level.Looks.Find(l => l.Id == move.Id).Kind == "read" ? "act.read" : "act.look" }
                    : new[] { move.Word };
            const int keep = 12;
            int from = Math.Max(0, run.Told.Count - keep);
            var told = new StoryTold[run.Told.Count - from];
            for (int i = 0; i < told.Length; i++) told[i] = run.Told[from + i];
            Fighter me = run.Stage.World.Fighters[0];
            var open = new List<string>();
            foreach (StoryDoor door in run.Stage.Place.Doors)
                if (StoryRules.StandsOpen(run.Level, run.Level.Links.Find(l => l.Key == door.Link), run.Facts)) open.Add(door.Link);
            double[] ask = _link.Ask;
            string asked = null;
            if (ask != null)
            {
                double feet = me.X[Hacs.Sim.P.Pelvis * 3 + 1] - 0.9;
                double floor = Hacs.Sim.Physics.Terrain.FloorAt(run.Stage.World.Arena.Terrain, ask[0], ask[1], feet + 3);
                asked = run.Stage.Minds.WouldSee(run.Stage.World, run.Level, run.Facts, ask[0], ask[1], double.IsInfinity(floor) || double.IsNaN(floor) ? feet : floor);
            }
            StoryBreath breath = run.Stage.Minds.Breath;
            int leftsAsked = _link.LeftsAsked;
            if (leftsAsked != _leftAsked) { _leftAsked = leftsAsked; _left = _chosen ? run.Left() : null; }
            _link.Publish(new StoryView
            {
                Ear = new[] { me.X[Hacs.Sim.P.Head * 3], me.X[Hacs.Sim.P.Head * 3 + 1], me.X[Hacs.Sim.P.Head * 3 + 2] }, Asleep = run.Stage.Minds.Asleep(run.Stage.World), Working = run.Stage.Minds.AtWork(run.Stage.World), Bound = run.Stage.Bound(run.Facts),
                Left = _left, LeftAsked = _leftAsked, Card = run.Ended != null ? run.Card().ToArray() : null, Found = run.Seen().ToArray(),
                Why = _why, Remade = run.Remade, Lost = _lost,
                Dark = run.Stage.Place.Opening?.Dark(run.Stage.World) ?? 0, Cry = run.Stage.Place.Opening?.Cry ?? run.Stage.Minds.Scream?.Cry, Who = run.Level.Settings.Players.Find(p => run.Facts.Flags.Contains(p.Flag))?.Id,
                Choose = _chosen ? null : run.Level.Settings.Players.ConvertAll(p => p.Id).ToArray(),
                Sounds = run.Stage.Minds.Heard(run.Stage.World).ToArray(), Nearest = run.Stage.Minds.Nearest(run.Stage.World), Air = breath?.Air, Holding = breath?.Held ?? false, BreathReach = breath?.Reach ?? 0, Spent = breath?.Spentness ?? 0, Chill = breath?.Chill ?? 0,
                Lanterns = run.Stage.Minds.Lanterns(run.Stage.World), Steel = me.Walking != true, Armed = me.Weapon?.Held == true || me.OffWeapon?.Held == true, Held = new List<string>(run.Facts.Held).ToArray(), AskedAt = ask, Asked = asked,
                Story = run.Level.Id, Area = run.Facts.Area, Prompt = prompt, Told = told, ToldFrom = from + 1,
                Bell = StoryClock.BellOfDay(run.Level, run.Facts), Bells = run.Level.Settings.Bells, Tide = StoryClock.Tide(run.Level, run.Facts),
                WaterLevel = run.Stage.WaterLevel, Low = me.Crawling == true || me.State != "up", TooLow = run.Stage.Minds.Stooped >= 2, Down = run.Down, Cause = run.Down && run.Stage != null ? StoryDeath.Cause(run.Stage.World) : null, Deaths = run.Facts.Deaths, Ended = run.Ended?.Id, Hunted = run.Stage.Minds.AnyAlert(),
                Save = _saved, Saves = _saves, Bouts = _bouts, Open = open.ToArray(), Surf = run.Stage.Minds.Surf(me), Roofed = run.Stage.Minds.Roofed(me), Seen = run.Stage.Minds.InSight(run.Stage.World, run.Level).ToArray(), Steps = run.Stage.Minds.Steps(run.Stage.World).ToArray(), Own = run.Stage.Minds.Own(run.Stage.World, run.Facts),
                Lit = run.Stage.Minds.LitOn(run.Stage.World, run.Level, me),
            });
        }
    }
}
