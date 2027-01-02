// A run of a story: the level, the facts, what the screen has still to be told, the last fire's save, and (where the story is played in a
// world) the stage. The same run walks a level as a graph alone, with no world: that is how a level's routes are proved (StoryWalk) and how
// the module is tested without a simulation.
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;

namespace Hacs.Story
{
    public sealed class StoryRun
    {
        public readonly StoryLevel Level;
        public StoryFacts Facts;
        /// <summary>What the screen is to be told, oldest first; the host takes them off.</summary>
        public readonly List<StoryTold> Told = new List<StoryTold>();
        /// <summary>The save to wake from: made at the start and at every rest.</summary>
        public string LastSave;
        /// <summary>The ending reached; null while the story goes on.</summary>
        public StoryEnding Ended;
        /// <summary>The world's side; null for the graph alone.</summary>
        public readonly StoryStage Stage;
        /// <summary>The player is down in the world: the host calls Die.</summary>
        public bool Down;

        private StoryRun(StoryLevel level, StoryStage stage)
        {
            Level = level;
            Stage = stage;
        }

        /// <summary>A new run from the level's start; with a stage, its world is made.</summary>
        public static StoryRun Begin(StoryLevel level, StoryStage stage = null, string who = null)
        {
            var run = new StoryRun(level, stage) { Facts = StoryRules.Begin(level) };
            // (who is played, where the level gives a choice: a fact like any other, so that endings and the save have it)
            if (level.Settings.Players.Count > 0) run.Facts.Flags.Add((level.Settings.Players.Find(p => p.Id == who) ?? level.Settings.Players[0]).Flag);
            stage?.Make(run.Facts, null, 0);
            if (level.Settings.StartSay != null) run.Told.Add(new StoryTold { Type = "say", Word = level.Settings.StartSay, Id = "start" });
            foreach (string then in level.Settings.StartThen) run.Told.Add(new StoryTold { Type = "say", Word = then, Id = "start" });
            run.LastSave = run.Save();
            return run;
        }

        private const string LeftHead = "{\"kind\": \"story-left\", \"last\": ";

        /// <summary>
        /// The night as it stands, for a player who leaves the game: this moment's save with the last fire's inside it, so that a later fall still wakes him there. Null where it is not kept:
        /// while somebody is after him, while he lies struck down, in the black of its beginning, and once it is over.
        /// </summary>
        public string Left()
        {
            if (Stage == null || Ended != null || Down || Stage.World.Fighters[0].State != "up" || Stage.Minds.AnyAlert()) return null;
            // (nor in the black of the beginning: a night taken up again has none of it, and would begin in the middle of the scream)
            if (Stage.Place.Opening != null && Stage.Place.Opening.Dark(Stage.World) > 0) return null;
            return LeftHead + LastSave.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}\n" + LastSave + Save();
        }

        /// <summary>The save was of the place as it was before the game changed it: the night goes on at his last fire, with what he knows and carries (Load).</summary>
        public bool Remade;

        /// <summary>The text has a save's shape (a left night: both of its saves): what a file written before saves were sealed is asked.</summary>
        public static bool Reads(string text)
        {
            try
            {
                string now = Now(text, out string last);
                if (!ReferenceEquals(now, last)) StorySave.Of(last);
                StorySave.Of(now);
                return true;
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { return false; }
        }

        /// <summary>The save of the moment out of a text that may be one left in the middle of the night (Left), and the last fire's; of any other the text itself, twice.</summary>
        public static string Now(string text, out string last)
        {
            last = text;
            if (text == null || !text.StartsWith(LeftHead, StringComparison.Ordinal)) return text;
            int line = text.IndexOf('\n');
            int length = int.Parse(text.Substring(LeftHead.Length, line - 1 - LeftHead.Length), System.Globalization.CultureInfo.InvariantCulture);
            last = text.Substring(line + 1, length);
            return text.Substring(line + 1 + length);
        }

        /// <summary>The run a save holds; with a stage, its world is loaded and bound again.</summary>
        public static StoryRun Load(StoryLevel level, string text, StoryStage stage = null)
        {
            text = Now(text, out string last);
            StorySave save = StorySave.Of(text);
            if (save.Level != level.Id) throw new FormatException("the save is of " + save.Level + ", not of " + level.Id);
            var run = new StoryRun(level, stage) { Facts = save.Facts, LastSave = last };
            // (a world made of another state of the place is not stood on: its men are others and its ground is not what is drawn. What he knows and carries he keeps, at the last fire.)
            bool gone = !level.HasArea(run.Facts.Area);
            if (gone) run.Facts.Area = level.Settings.Start;
            if (run.Facts.Fire != null && !level.HasArea(run.Facts.Fire)) run.Facts.Fire = null;
            if (stage != null && save.World != null && (gone || save.Place != stage.Place.Stamp))
            {
                stage.Make(run.Facts, null, run.Facts.Bells);
                if (run.Facts.Fire != null && stage.FireAt(run.Facts.Fire) is double[] fire) { run.Facts.Area = run.Facts.Fire; stage.Make(run.Facts, fire, run.Facts.Bells); }
                else run.Facts.Area = level.Settings.Start;
                run.LastSave = run.Save();
                run.Remade = true;
            }
            else stage?.Load(save, run.Facts);
            run.ReadEnding();
            return run;
        }

        /// <summary>The run as a save's text, now.</summary>
        public string Save() => new StorySave { Level = Level.Id, Facts = Facts, Place = Stage?.Place.Stamp, Bearings = Stage?.World == null ? null : Hacs.Sim.Engine.Fighter.BearingsOf(Stage.World), Minds = Stage?.Minds?.ToJson(Stage.World), World = Stage?.WorldJson() }.ToText();

        /// <summary>Every move there is now (StoryRules.Moves).</summary>
        public List<StoryMove> Moves() => Ended != null ? new List<StoryMove>() : StoryRules.Moves(Level, Facts);

        /// <summary>The one context action now: in a world, of what the player stands at; null for nothing. Nobody sits down by a fire while a man is after him.</summary>
        public StoryMove Context() =>
            Ended != null ? null : Stage?.OnAMan(Facts) ?? StoryRules.Context(Level, Facts, Stage == null ? (Predicate<StoryMove>)null : move => (move.Kind != StoryMoveKind.Rest || !Stage.Minds.AnyAlert()) && Stage.AtHand(Facts, move));

        /// <summary>The world is to be shown anew though it is the same one: somebody in it wears other clothes now. The host takes it off.</summary>
        public bool Redrawn;

        /// <summary>
        /// Does a move. In a world a link is not walked by a move (the body walks it, and the stage's step says where it is): the move only
        /// opens its door. A rest relieves the watch, makes the world anew round the fire (posts filled, the player whole) and saves.
        /// </summary>
        public void Do(StoryMove move)
        {
            if (Ended != null) throw new InvalidOperationException("the story has ended: " + Ended.Id);
            if (move == null) throw new ArgumentNullException(nameof(move));
            if (move.Kind == StoryMoveKind.Leave)
            {
                // (he does not leave without the man he freed)
                if (Stage?.LeftBehind(Facts) != null) Told.Add(new StoryTold { Type = "say", Word = "say.not_with_you", Id = "leave" });
                else End();
                return;
            }
            if (Stage != null && move.Kind == StoryMoveKind.Walk) StoryRules.Open(move.Link, Facts.Area, Facts);
            else StoryRules.Apply(Level, Facts, move, Told);
            if (Stage != null && move.Kind == StoryMoveKind.Act)
            {
                Stage.Sounded(move.Id);
                if (Stage.Done(move.Id, Facts)) Redrawn = true;
            }
            if (Stage != null && move.Kind == StoryMoveKind.Take && Stage.Took(move.Id, Facts)) Redrawn = true;
            if (move.Kind == StoryMoveKind.Rest)
            {
                Stage?.Make(Facts, Stage.FireAt(Facts.Area), Facts.Bells);
                LastSave = Save();
            }
            Stage?.KeepDoors(Facts);
            ReadEnding();
        }

        /// <summary>The world's body has come into an area (the stage's step calls this).</summary>
        public void Entered(string area)
        {
            if (Ended != null || area == Facts.Area || !Level.HasArea(area)) return;
            StoryRules.Enter(Level, Facts, area, Told);
            ReadEnding();
        }

        // (in a world whose level asks, the story is left by the player's own act; the graph alone ends where it can)
        private void ReadEnding()
        {
            if (Stage == null || !Level.Settings.LeaveAsks) End();
        }

        private void End()
        {
            Ended = StoryRules.Ending(Level, Facts);
            if (Ended != null) Told.Add(new StoryTold { Type = "ending", Word = "end." + Ended.Id, Id = Ended.Id });
        }

        /// <summary>What the ending's card says of this run, in order (the words' keys); empty before it.</summary>
        public List<string> Card()
        {
            var lines = new List<string>();
            if (Ended != null) foreach (StoryCard line in Ended.Card) if (line.Told(Facts, StoryClock.Tide(Level, Facts))) lines.Add(line.Word);
            return lines;
        }

        /// <summary>What was looked at and read so far, in the level's order (their names are "look." + id + ".name").</summary>
        public List<string> Seen()
        {
            var seen = new List<string>();
            for (int i = 0; i < Level.Looks.Count; i++) if (Facts.Marks.Contains("seen." + Level.Looks[i].Id)) seen.Add(Level.Looks[i].Id);
            return seen;
        }

        /// <summary>
        /// A death: the player wakes at the last fire (or the start: the level's death_returns_to) with the facts that save holds. The watch
        /// has been relieved: the posts are filled, and only those who stay dead (StoryRules.StaysDead) are still dead, where they fell. The
        /// deaths are counted.
        /// </summary>
        public void Die()
        {
            StoryFacts was = Facts;
            StorySave save = StorySave.Of(LastSave);
            Facts = save.Facts.Clone();
            Facts.Deaths = was.Deaths + 1;
            foreach (string id in was.Dead)
            {
                if (!StoryRules.StaysDead(Level, was, id)) continue;
                Facts.Dead.Add(id);
                if (was.Fell.TryGetValue(id, out double[] at)) Facts.Fell[id] = at;
                if (was.Marks.Contains("serves." + id)) Facts.Marks.Add("serves." + id);
                StoryRules.Fallen(Level, Facts, id, was.Marks.Contains("by_hand." + id));
            }
            StoryRules.Relieve(Level, Facts);
            bool atStart = Level.Settings.DeathReturnsTo == "start" || Facts.Fire == null;
            if (atStart) Facts.Area = Level.Settings.Start;
            Stage?.Make(Facts, atStart ? null : Stage.FireAt(Facts.Fire), Facts.Bells + Facts.Deaths * 7919);
            Down = false;
            Ended = null;
            Told.Add(new StoryTold { Type = "death", Word = "say.death" });
            LastSave = Save();
        }
    }

    /// <summary>
    /// A level's graph walked by the rules themselves: every state that can be reached from the start (a state is StoryLevel.KeyOf: the area,
    /// the tide, the gating things held and the facts set), with one set of facts kept for each. The proof of a level's routes is made of this.
    /// </summary>
    public sealed class StoryWalk
    {
        /// <summary>Each state reached, by its key, with facts that reach it (the first found, breadth first: the fewest moves).</summary>
        public readonly Dictionary<long, StoryFacts> States = new Dictionary<long, StoryFacts>();
        /// <summary>The states in the order found.</summary>
        public readonly List<long> Order = new List<long>();
        /// <summary>For each state, the states one move on.</summary>
        public readonly Dictionary<long, List<long>> Next = new Dictionary<long, List<long>>();

        /// <summary>Walks the level. `pastEndings`: go on through an ending as if it were none (can the body always get home?).</summary>
        public static StoryWalk Of(StoryLevel level, bool pastEndings = false, ICollection<string> ways = null)
        {
            var walk = new StoryWalk();
            StoryFacts start = StoryRules.Begin(level);
            var queue = new Queue<long>();
            walk.Add(level.KeyOf(start), start, queue);
            while (queue.Count > 0)
            {
                long key = queue.Dequeue();
                StoryFacts facts = walk.States[key];
                var next = new List<long>();
                walk.Next[key] = next;
                if (!pastEndings && StoryRules.Ending(level, facts) != null) continue;
                List<StoryMove> moves = StoryRules.Moves(level, facts, ways);
                for (int i = 0; i < moves.Count; i++)
                {
                    StoryFacts after = facts.Clone();
                    StoryRules.Apply(level, after, moves[i]);
                    long to = level.KeyOf(after);
                    next.Add(to);
                    walk.Add(to, after, queue);
                }
            }
            return walk;
        }

        private void Add(long key, StoryFacts facts, Queue<long> queue)
        {
            if (States.ContainsKey(key)) return;
            States[key] = facts;
            Order.Add(key);
            queue.Enqueue(key);
        }

        /// <summary>The states from which one of `targets` can be reached (the targets among them).</summary>
        public HashSet<long> CanReach(IEnumerable<long> targets)
        {
            var back = new Dictionary<long, List<long>>();
            foreach (KeyValuePair<long, List<long>> from in Next)
                for (int i = 0; i < from.Value.Count; i++)
                {
                    if (!back.TryGetValue(from.Value[i], out List<long> list)) back[from.Value[i]] = list = new List<long>();
                    list.Add(from.Key);
                }
            var ok = new HashSet<long>(targets);
            var queue = new Queue<long>(ok);
            while (queue.Count > 0)
            {
                if (!back.TryGetValue(queue.Dequeue(), out List<long> list)) continue;
                for (int i = 0; i < list.Count; i++) if (ok.Add(list[i])) queue.Enqueue(list[i]);
            }
            return ok;
        }
    }
}
