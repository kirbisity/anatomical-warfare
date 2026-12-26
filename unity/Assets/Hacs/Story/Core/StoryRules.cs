// What can be done from a set of facts, and what doing it changes: walking a link, taking a thing, doing a deed, resting at a fire, waiting
// for the tide. Doors and keys are here (a link's needs, the side it opens from), the triggers, the one context action and the endings.
// Nothing here knows a level by name: every rule is a reading of the level's data.
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;

namespace Hacs.Story
{
    public enum StoryMoveKind { Walk, Take, Act, Rest, Wait, Leave, Look }

    /// <summary>One thing the player can do now.</summary>
    public sealed class StoryMove
    {
        public StoryMoveKind Kind;
        /// <summary>Walk: the area gone to. Take: the item. Act: the action. Rest: the fire's area. Wait: null.</summary>
        public string Id;
        /// <summary>Walk: the link walked.</summary>
        public StoryLink Link;

        /// <summary>The move's key in the words: "act.&lt;id&gt;" for a deed, "act.take", "act.open", "act.rest", "act.wait".</summary>
        public string Word => Kind == StoryMoveKind.Act ? "act." + Id : Kind == StoryMoveKind.Take ? "act.take" : Kind == StoryMoveKind.Walk ? "act.open" : Kind == StoryMoveKind.Rest ? "act.rest" : Kind == StoryMoveKind.Leave ? "act.leave" : Kind == StoryMoveKind.Look ? "act.look" : "act.wait";

        public override string ToString() => Kind == StoryMoveKind.Walk ? Id : Kind == StoryMoveKind.Act ? "!" + Id : Kind == StoryMoveKind.Take ? "take " + Id : Kind == StoryMoveKind.Rest ? "rest" : Kind == StoryMoveKind.Leave ? "leave" : Kind == StoryMoveKind.Look ? "look " + Id : "wait";
    }

    /// <summary>Something the screen is to be told, in order: a line of the words, an ending, a death.</summary>
    public sealed class StoryTold
    {
        /// <summary>"say", "taken", "done", "rested", "ending", "death", "locked".</summary>
        public string Type;
        /// <summary>The key of its line in the words.</summary>
        public string Word;
        public string Id;
    }

    public static class StoryRules
    {
        /// <summary>The facts a run begins with.</summary>
        public static StoryFacts Begin(StoryLevel level) => new StoryFacts { Area = level.Settings.Start };

        /// <summary>Whether the link can be walked from `from` now; `why` is "tide", "key", "side" or "oneway" where it cannot.</summary>
        public static bool CanPass(StoryLevel level, StoryLink link, string from, StoryFacts facts, out string why)
        {
            why = null;
            if (link.OneWay && from != link.A) { why = "oneway"; return false; }
            if (!link.Needs.Met(facts, StoryClock.Tide(level, facts)))
            {
                why = link.Needs.Tide != null && link.Needs.Tide != StoryClock.Tide(level, facts) ? "tide" : "key";
                return false;
            }
            if (link.OpensFrom != null && link.OpensFrom != StoryLink.EitherSide && from != link.OpensFrom && !facts.Flags.Contains(link.Flag)) { why = "side"; return false; }
            return true;
        }

        /// <summary>
        /// Every move there is from these facts, in the level's order: wait, the things to take, the deeds, the fire, the links. `ways`: only
        /// links of those ways (and the shared ones, "core").
        /// </summary>
        public static List<StoryMove> Moves(StoryLevel level, StoryFacts facts, ICollection<string> ways = null)
        {
            var moves = new List<StoryMove> { new StoryMove { Kind = StoryMoveKind.Wait } };
            string tide = StoryClock.Tide(level, facts);
            for (int i = 0; i < level.Items.Count; i++)
            {
                StoryItem item = level.Items[i];
                if (item.At.Contains(facts.Area) && !facts.Held.Contains(item.Id)) moves.Add(new StoryMove { Kind = StoryMoveKind.Take, Id = item.Id });
            }
            for (int i = 0; i < level.Actions.Count; i++)
            {
                StoryAction action = level.Actions[i];
                if (!action.Aside && action.At == facts.Area && !facts.Flags.Contains(action.Sets) && action.Needs.Met(facts, tide)) moves.Add(new StoryMove { Kind = StoryMoveKind.Act, Id = action.Id });
            }
            if (level.Area(facts.Area).Fire) moves.Add(new StoryMove { Kind = StoryMoveKind.Rest, Id = facts.Area });
            IReadOnlyList<StoryLink> links = level.LinksAt(facts.Area);
            for (int i = 0; i < links.Count; i++)
            {
                StoryLink link = links[i];
                if (ways != null && !Shares(link.Ways, ways)) continue;
                if (CanPass(level, link, facts.Area, facts, out string _)) moves.Add(new StoryMove { Kind = StoryMoveKind.Walk, Id = link.Other(facts.Area), Link = link });
            }
            return moves;
        }

        private static bool Shares(List<string> of, ICollection<string> ways)
        {
            for (int i = 0; i < of.Count; i++) if (of[i] == "core" || ways.Contains(of[i])) return true;
            return false;
        }

        /// <summary>Does the move: the facts change, and what the screen is to hear is added to `told` (if given). The move must be one of Moves.</summary>
        public static void Apply(StoryLevel level, StoryFacts facts, StoryMove move, List<StoryTold> told = null)
        {
            switch (move.Kind)
            {
                case StoryMoveKind.Wait:
                    StoryClock.Pass(facts, 1);
                    break;
                case StoryMoveKind.Take:
                    facts.Held.Add(move.Id);
                    told?.Add(new StoryTold { Type = "taken", Word = "item." + move.Id, Id = move.Id });
                    if (level.Settings.ItemsSay) told?.Add(new StoryTold { Type = "look", Word = "item." + move.Id + ".why", Id = move.Id });
                    break;
                case StoryMoveKind.Act:
                    StoryAction deed = level.Actions.Find(a => a.Id == move.Id);
                    Done(deed, facts);
                    facts.Marks.Add("did." + move.Id);
                    told?.Add(new StoryTold { Type = "done", Word = deed.Say ?? "act." + move.Id, Id = move.Id });
                    break;
                case StoryMoveKind.Rest:
                    StoryClock.Rest(level, facts);
                    Relieve(level, facts);
                    facts.Fire = facts.Area;
                    told?.Add(new StoryTold { Type = "rested", Word = "say.rest", Id = facts.Area });
                    if (level.Settings.BellSays) told?.Add(new StoryTold { Type = "say", Word = "bell." + StoryScore.Strokes(StoryClock.BellOfDay(level, facts)), Id = "bell" });
                    if (level.Settings.TideSays) told?.Add(new StoryTold { Type = "say", Word = "tide." + StoryClock.Tide(level, facts), Id = "tide" });
                    break;
                case StoryMoveKind.Look:
                    facts.Marks.Add("seen." + move.Id);
                    told?.Add(new StoryTold { Type = "look", Word = "look." + move.Id, Id = move.Id });
                    break;
                case StoryMoveKind.Walk:
                    Open(move.Link, facts.Area, facts);
                    Enter(level, facts, move.Id, told);
                    break;
            }
        }

        private static void Done(StoryAction deed, StoryFacts facts)
        {
            facts.Flags.Add(deed.Sets);
            if (deed.Unlocks != null) facts.Marks.Add("unlocked." + deed.Unlocks);
            if (deed.Clears != null) facts.Flags.Remove(deed.Clears);
        }

        /// <summary>
        /// A man of the place is dead, by whatever hand: the deeds that are his death are done. `mine`: by the player's own (marked "by_hand.&lt;id&gt;"). Also what a save older than
        /// the death is put right with.
        /// </summary>
        public static void Fallen(StoryLevel level, StoryFacts facts, string id, bool mine, List<StoryTold> told = null)
        {
            if (mine) facts.Marks.Add("by_hand." + id);
            for (int i = 0; i < level.Actions.Count; i++)
            {
                StoryAction deed = level.Actions[i];
                if (deed.By != StoryAction.Death || deed.Of != id || facts.Flags.Contains(deed.Sets)) continue;
                Done(deed, facts);
                if (deed.Say != null) told?.Add(new StoryTold { Type = "say", Word = deed.Say, Id = deed.Id });
            }
        }

        /// <summary>
        /// The watch is relieved (a rest, and the waking after a death): the facts the level names are undone (the gate is shut again), doors
        /// with a key lock again if it says so, and the posts are filled: unless every dead man stays dead, only the named ones and those
        /// who only serve (marked "serves.&lt;id&gt;" when they fell) do. What is carried, what was told and every door opened from its own
        /// side stay.
        /// </summary>
        public static void Relieve(StoryLevel level, StoryFacts facts)
        {
            StorySettings set = level.Settings;
            for (int i = 0; i < set.RestResets.Count; i++) facts.Flags.Remove(set.RestResets[i]);
            if (set.RestRelocks) facts.Marks.RemoveWhere(mark => mark.StartsWith("unlocked.", StringComparison.Ordinal));
            if (set.DeadStayDead) return;
            var back = new List<string>();
            foreach (string id in facts.Dead) if (!StaysDead(level, facts, id)) back.Add(id);
            for (int i = 0; i < back.Count; i++)
            {
                facts.Dead.Remove(back[i]);
                facts.Fell.Remove(back[i]);
            }
        }

        /// <summary>Whether that dead man stays dead through a relief.</summary>
        public static bool StaysDead(StoryLevel level, StoryFacts facts, string id) =>
            level.Settings.DeadStayDead || level.Settings.StayDead.Contains(id) || facts.Marks.Contains("serves." + id);

        /// <summary>A door opened from `from`: one that opens from that side stays open (its fact is set); a door with a key is marked unlocked.</summary>
        public static void Open(StoryLink link, string from, StoryFacts facts)
        {
            if (link.OpensFrom == from || link.OpensFrom == StoryLink.EitherSide) facts.Flags.Add(link.Flag);
            if (link.Needs.AsksItem()) facts.Marks.Add("unlocked." + link.Key);
        }

        /// <summary>The player comes into an area: the room is counted and its triggers fire.</summary>
        public static void Enter(StoryLevel level, StoryFacts facts, string area, List<StoryTold> told = null)
        {
            if (facts.Area == area) return;
            facts.Area = area;
            facts.Rooms += 1;
            string tide = StoryClock.Tide(level, facts);
            for (int i = 0; i < level.Triggers.Count; i++)
            {
                StoryTrigger trigger = level.Triggers[i];
                if (trigger.Enter != area || !trigger.Needs.Met(facts, tide)) continue;
                if (trigger.Once && !facts.Marks.Add("fired." + trigger.Id)) continue;
                for (int k = 0; k < trigger.Sets.Count; k++) facts.Flags.Add(trigger.Sets[k]);
                if (trigger.Say != null) told?.Add(new StoryTold { Type = "say", Word = trigger.Say, Id = trigger.Id });
            }
        }

        /// <summary>The ending these facts are, where the player stands; null where the story goes on.</summary>
        public static StoryEnding Ending(StoryLevel level, StoryFacts facts)
        {
            string tide = StoryClock.Tide(level, facts);
            for (int i = 0; i < level.Ends.Count; i++)
            {
                StoryEnding end = level.Ends[i];
                if (!end.At.Contains(facts.Area) || !end.Needs.Met(facts, tide)) continue;
                if (end.Unless != null && end.Unless.Met(facts, tide)) continue;
                return end;
            }
            return null;
        }

        /// <summary>
        /// The one context action: of what there is to do here, the first by the level's order of kinds (settings.context). `atHand` narrows it
        /// to what the player stands at (a world's reach); null takes the whole area. A locked door is not offered: null where nothing is.
        /// </summary>
        public static StoryMove Context(StoryLevel level, StoryFacts facts, Predicate<StoryMove> atHand = null)
        {
            List<StoryMove> moves = Moves(level, facts);
            if (level.Settings.LeaveAsks && Ending(level, facts) != null) moves.Add(new StoryMove { Kind = StoryMoveKind.Leave, Id = facts.Area });
            // (what there is to look at is a thing of the world: the graph knows none of it, and a thing looked at once is in the list and offered no more)
            if (atHand != null)
                for (int i = 0; i < level.Looks.Count; i++)
                    if (level.Looks[i].Of == null && !facts.Marks.Contains("seen." + level.Looks[i].Id) && level.Looks[i].Needs.Met(facts, StoryClock.Tide(level, facts)))
                        moves.Add(new StoryMove { Kind = StoryMoveKind.Look, Id = level.Looks[i].Id });
            if (atHand != null)
                foreach (StoryAction deed in level.Actions)
                    if (deed.Aside && deed.At == facts.Area && !facts.Flags.Contains(deed.Sets) && deed.Needs.Met(facts, StoryClock.Tide(level, facts))) moves.Add(new StoryMove { Kind = StoryMoveKind.Act, Id = deed.Id });
            List<string> order = level.Settings.Context;
            for (int k = 0; k < order.Count; k++)
            {
                for (int i = 0; i < moves.Count; i++)
                {
                    StoryMove move = moves[i];
                    if (KindWord(move) != order[k]) continue;
                    // (Of the links only a door still shut is a thing to do: the rest are walked.)
                    if (move.Kind == StoryMoveKind.Walk && !Shut(move.Link, facts)) continue;
                    // (Waiting is offered only where a tide holds a way here.)
                    if (move.Kind == StoryMoveKind.Wait && !TideHoldsAWay(level, facts)) continue;
                    if (atHand != null && (!atHand(move) || (move.Kind == StoryMoveKind.Walk && !Offered(move.Link, facts)))) continue;
                    return move;
                }
            }
            return null;
        }

        /// <summary>
        /// Whether the hand is offered a way here, in a world: not a hidden one whose sign, on this side of it, he has not looked at; nor a gate that is the watch's to open, from outside.
        /// </summary>
        public static bool Offered(StoryLink link, StoryFacts facts) =>
            link.LetInAt != facts.Area && (!link.Hidden || link.Sign == null || link.SignAt != facts.Area || facts.Marks.Contains("seen." + link.Sign));

        private static string KindWord(StoryMove move) =>
            move.Kind == StoryMoveKind.Act ? "act" : move.Kind == StoryMoveKind.Take ? "take" : move.Kind == StoryMoveKind.Walk ? "open" : move.Kind == StoryMoveKind.Rest ? "rest" : move.Kind == StoryMoveKind.Leave ? "leave" : move.Kind == StoryMoveKind.Look ? "look" : "wait";

        /// <summary>Whether a door is one the hand has still to open: it opens from a side and has not been, or it has a key and has not been unlocked.</summary>
        public static bool Shut(StoryLink link, StoryFacts facts) =>
            (link.OpensFrom != null && !facts.Flags.Contains(link.Flag)) || (link.Needs.AsksItem() && !facts.Marks.Contains("unlocked." + link.Key) && !link.Needs.Met(facts, null, false));

        /// <summary>
        /// Whether the way stands open in the world now, with nobody's hand on it: no gate at all; or opened from its side before; or unlocked
        /// before; or its needs met by the tide and the facts alone.
        /// </summary>
        public static bool StandsOpen(StoryLevel level, StoryLink link, StoryFacts facts)
        {
            if (!link.Gated) return true;
            if (link.OpensFrom != null) return facts.Flags.Contains(link.Flag) && link.Needs.Met(facts, StoryClock.Tide(level, facts));
            if (!link.Needs.AsksItem()) return link.Needs.Met(facts, StoryClock.Tide(level, facts));
            return facts.Marks.Contains("unlocked." + link.Key) || link.Needs.Met(facts, StoryClock.Tide(level, facts), false);
        }

        private static bool TideHoldsAWay(StoryLevel level, StoryFacts facts)
        {
            IReadOnlyList<StoryLink> links = level.LinksAt(facts.Area);
            string tide = StoryClock.Tide(level, facts);
            for (int i = 0; i < links.Count; i++) if (links[i].Needs.Tide != null && links[i].Needs.Tide != tide) return true;
            return false;
        }
    }
}
