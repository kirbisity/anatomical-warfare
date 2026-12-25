// The facts of a run: where the player is, what bell and tide it is, what is held, what has been done, who is dead, where the last fire
// was. Everything the story remembers is here and nowhere else, so a save is these facts (and the world, where there is one) and an ending
// is a reading of them.
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim;

namespace Hacs.Story
{
    public sealed class StoryFacts
    {
        /// <summary>The area the player is in.</summary>
        public string Area;
        /// <summary>Bells gone by since the start.</summary>
        public int Bells;
        /// <summary>Bells the tide has moved by since the start (a rest may move the bell and not the tide: the level's rest_moves).</summary>
        public int TideBells;
        /// <summary>Items held.</summary>
        public readonly SortedSet<string> Held = new SortedSet<string>(StringComparer.Ordinal);
        /// <summary>Facts set (the level's `flags`): doors opened from their side, deeds done.</summary>
        public readonly SortedSet<string> Flags = new SortedSet<string>(StringComparer.Ordinal);
        /// <summary>What gates nothing and is still remembered: triggers fired, doors unlocked by hand, how the player carries himself.</summary>
        public readonly SortedSet<string> Marks = new SortedSet<string>(StringComparer.Ordinal);
        /// <summary>The men who are dead (their ids in the place's data).</summary>
        public readonly SortedSet<string> Dead = new SortedSet<string>(StringComparer.Ordinal);
        /// <summary>Where each of the dead fell, [x, floor, z], where a world knew it.</summary>
        public readonly SortedDictionary<string, double[]> Fell = new SortedDictionary<string, double[]>(StringComparer.Ordinal);
        /// <summary>The area of the fire last rested at; null before the first rest.</summary>
        public string Fire;
        /// <summary>Deaths so far.</summary>
        public int Deaths;
        /// <summary>Rooms entered so far.</summary>
        public int Rooms;

        public StoryFacts Clone()
        {
            var copy = new StoryFacts { Area = Area, Bells = Bells, TideBells = TideBells, Fire = Fire, Deaths = Deaths, Rooms = Rooms };
            copy.Held.UnionWith(Held);
            copy.Flags.UnionWith(Flags);
            copy.Marks.UnionWith(Marks);
            copy.Dead.UnionWith(Dead);
            foreach (KeyValuePair<string, double[]> fell in Fell) copy.Fell[fell.Key] = (double[])fell.Value.Clone();
            return copy;
        }

        /// <summary>Whether every fact is the same.</summary>
        public bool Same(StoryFacts other) =>
            other != null && Area == other.Area && Bells == other.Bells && TideBells == other.TideBells && Fire == other.Fire && Deaths == other.Deaths && Rooms == other.Rooms
            && Held.SetEquals(other.Held) && Flags.SetEquals(other.Flags) && Marks.SetEquals(other.Marks) && Dead.SetEquals(other.Dead) && SameFell(other);

        private bool SameFell(StoryFacts other)
        {
            if (Fell.Count != other.Fell.Count) return false;
            foreach (KeyValuePair<string, double[]> fell in Fell)
            {
                if (!other.Fell.TryGetValue(fell.Key, out double[] at) || at.Length != fell.Value.Length) return false;
                for (int i = 0; i < at.Length; i++) if (at[i] != fell.Value[i]) return false;
            }
            return true;
        }

        /// <summary>The facts as one line of JSON, its keys and its lists in a fixed order: the same facts, the same text.</summary>
        public string ToJson()
        {
            var text = new StringBuilder(256);
            text.Append("{\"area\": ").Append(Quote(Area));
            text.Append(", \"bells\": ").Append(Bells).Append(", \"tide_bells\": ").Append(TideBells);
            text.Append(", \"fire\": ").Append(Fire == null ? "null" : Quote(Fire));
            text.Append(", \"deaths\": ").Append(Deaths).Append(", \"rooms\": ").Append(Rooms);
            List(text, "held", Held);
            List(text, "flags", Flags);
            List(text, "marks", Marks);
            List(text, "dead", Dead);
            text.Append(", \"fell\": {");
            bool first = true;
            foreach (KeyValuePair<string, double[]> fell in Fell)
            {
                if (!first) text.Append(", ");
                text.Append(Quote(fell.Key)).Append(": [").Append(DataWrite.NumberText(fell.Value[0])).Append(", ").Append(DataWrite.NumberText(fell.Value[1])).Append(", ").Append(DataWrite.NumberText(fell.Value[2])).Append(']');
                first = false;
            }
            text.Append('}');
            return text.Append('}').ToString();
        }

        /// <summary>The facts of a node written by ToJson.</summary>
        public static StoryFacts Of(DataNode node)
        {
            var facts = new StoryFacts { Area = node["area"].Text(), Bells = node["bells"].Int(), TideBells = node["tide_bells"].Int(), Fire = node["fire"].IsNull ? null : node["fire"].Text(), Deaths = node["deaths"].Int(), Rooms = node["rooms"].Int() };
            Read(node["held"], facts.Held);
            Read(node["flags"], facts.Flags);
            Read(node["marks"], facts.Marks);
            Read(node["dead"], facts.Dead);
            foreach (KeyValuePair<string, DataNode> fell in node["fell"].Members) facts.Fell[fell.Key] = new[] { fell.Value[0].Number(), fell.Value[1].Number(), fell.Value[2].Number() };
            return facts;
        }

        private static void Read(DataNode list, SortedSet<string> into)
        {
            for (int i = 0; i < list.Count; i++) into.Add(list[i].Text());
        }

        private static void List(StringBuilder text, string key, SortedSet<string> values)
        {
            text.Append(", \"").Append(key).Append("\": [");
            bool first = true;
            foreach (string value in values)
            {
                if (!first) text.Append(", ");
                text.Append(Quote(value));
                first = false;
            }
            text.Append(']');
        }

        internal static string Quote(string value)
        {
            var text = new StringBuilder(value.Length + 2).Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '"' || c == '\\') text.Append('\\').Append(c);
                else if (c < ' ') text.Append("\\u").Append(((int)c).ToString("x4"));
                else text.Append(c);
            }
            return text.Append('"').ToString();
        }
    }

    /// <summary>The bell and the tide. The bell counts the watches; the tide turns every `tide_every` bells. Both are read from the facts.</summary>
    public static class StoryClock
    {
        /// <summary>The bell of the day now: 0 to bells - 1.</summary>
        public static int BellOfDay(StoryLevel level, StoryFacts facts) => Mod(level.Settings.StartBell + facts.Bells, level.Settings.Bells);

        /// <summary>The tide now, as its place among the level's tides.</summary>
        public static int TideIndex(StoryLevel level, StoryFacts facts) =>
            Mod(level.Tides.IndexOf(level.Settings.StartTide) + facts.TideBells / level.Settings.TideEvery, level.Tides.Count);

        /// <summary>The tide now, by name.</summary>
        public static string Tide(StoryLevel level, StoryFacts facts) => level.Tides[TideIndex(level, facts)];

        /// <summary>Bells go by: the bell and the tide both move.</summary>
        public static void Pass(StoryFacts facts, int bells)
        {
            facts.Bells += bells;
            facts.TideBells += bells;
        }

        /// <summary>A rest at a fire: what the level's rest_moves names moves on by rest_bells.</summary>
        public static void Rest(StoryLevel level, StoryFacts facts)
        {
            if (level.Settings.RestMoves.Contains("bell")) facts.Bells += level.Settings.RestBells;
            if (level.Settings.RestMoves.Contains("tide")) facts.TideBells += level.Settings.RestBells;
        }

        /// <summary>Bells until the tide is the one named (0 if it is now); -1 if it is no tide.</summary>
        public static int BellsUntil(StoryLevel level, StoryFacts facts, string tide)
        {
            int want = level.Tides.IndexOf(tide);
            if (want < 0) return -1;
            int turns = Mod(want - TideIndex(level, facts), level.Tides.Count);
            return turns == 0 ? 0 : turns * level.Settings.TideEvery - facts.TideBells % level.Settings.TideEvery;
        }

        private static int Mod(int a, int n) => ((a % n) + n) % n;
    }
}
