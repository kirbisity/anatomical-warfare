// A save: the facts, the minds and (where the story runs in a world) the world, as text. The first line is the story's own (version 1, kind
// story-save); the world follows as the snapshot codec writes it (Engine/SnapshotCodec.cs), untouched. A world loaded from a save has no
// hooks bound (Engine/Stage.Hooks.cs): StoryStage.Bind binds them again, as after every load.
using Hacs.Sim.Foundation;
using System;
using Hacs.Sim;
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    public sealed class StorySave
    {
        public string Level;
        public StoryFacts Facts;
        /// <summary>The place the world was made of, by its stamp (StoryPlace.Stamp); null in a save older than that.</summary>
        public string Place;
        /// <summary>The minds' line (StoryMinds.ToJson); null where the story had none.</summary>
        public string Minds;
        /// <summary>The world's snapshot as JSON; null for a story with no world (the graph alone).</summary>
        public string World;

        /// <summary>How each man of the world carried himself (Fighter.Bearing), in its order; null in a save older than that.</summary>
        public System.Collections.Generic.List<string> Bearings;

        /// <summary>The save's text.</summary>
        public string ToText()
        {
            string head = "{\"version\": 1, \"kind\": \"story-save\", \"level\": " + StoryFacts.Quote(Level) + ", \"facts\": " + Facts.ToJson() + (Place == null ? "" : ", \"place\": " + StoryFacts.Quote(Place)) + (Bearings == null ? "" : ", \"bearings\": [" + string.Join(", ", Bearings.ConvertAll(b => StoryFacts.Quote(b))) + "]") + ", \"minds\": " + (Minds ?? "null") + ", \"world\": " + (World != null ? "true" : "false") + "}";
            return World == null ? head + "\n" : head + "\n" + World;
        }

        /// <summary>A save from its text. FormatException for anything else.</summary>
        public static StorySave Of(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            int line = text.IndexOf('\n');
            if (line < 0) throw new FormatException("story save: no first line");
            string headText = text.Substring(0, line);
            DataNode head = Data.Parse(headText, "story-save");
            if (head["kind"].Text() != "story-save") throw new FormatException("story save: kind is " + head["kind"].Text());
            var save = new StorySave { Level = head["level"].Text(), Facts = StoryFacts.Of(head["facts"]) };
            if (head.Has("place")) save.Place = head["place"].Text();
            if (head.Has("bearings")) { save.Bearings = new System.Collections.Generic.List<string>(); foreach (DataNode man in head["bearings"].Items) save.Bearings.Add(man.Text()); }
            if (!head["minds"].IsNull) save.Minds = MindsText(headText);
            if (head["world"].Bool())
            {
                save.World = text.Substring(line + 1);
                if (save.World.Length == 0) throw new FormatException("story save: it names a world and holds none");
            }
            return save;
        }

        /// <summary>The world of a save, loaded by the codec; null where it holds none. Its stage has no hooks yet.</summary>
        public World LoadWorld(SnapshotCodec codec)
        {
            if (World == null) return null;
            World world = codec.LoadProbe(SnapshotDoc.Parse(World));
            for (int i = 0; Bearings != null && i < Bearings.Count && i < world.Fighters.Count; i++) world.Fighters[i].Bear(world, Bearings[i]);
            return world;
        }

        // The minds' line as it was written (between `"minds": ` and `, "world": `): kept as text, read by StoryMinds.
        private static string MindsText(string head)
        {
            int from = head.IndexOf(", \"minds\": ", StringComparison.Ordinal) + 11;
            int to = head.LastIndexOf(", \"world\": ", StringComparison.Ordinal);
            return head.Substring(from, to - from);
        }
    }

    /// <summary>The words of a story in English and Chinese: stories/&lt;id&gt;/words.json, `{ "key": { "en": ..., "zh": ... } }` as the menu's tables.</summary>
    public sealed class StoryWords
    {
        private readonly OrderedMap<string, string[]> _words = new OrderedMap<string, string[]>();

        public static StoryWords Load(DataFolder content, string id) => Of(content.Parse("stories/" + id + "/words.json"));

        public static StoryWords Of(DataNode root)
        {
            if (root["kind"].Text() != "story-words") throw new FormatException(root.Path + ": kind is " + root["kind"].Text() + ", expected story-words");
            var words = new StoryWords();
            foreach (System.Collections.Generic.KeyValuePair<string, DataNode> word in root["words"].Members)
                words._words[word.Key] = new[] { word.Value["en"].Text(), word.Value["zh"].Text() };
            return words;
        }

        public int Count => _words.Count;

        public bool Has(string key) => _words.ContainsKey(key);

        /// <summary>The keys, in the file's order.</summary>
        public System.Collections.Generic.List<string> Keys()
        {
            var keys = new System.Collections.Generic.List<string>();
            _words.KeysInto(keys);
            return keys;
        }

        /// <summary>The line of that key in the language ("en" or "zh"; the game's own where none is given, Game/Words). Throws for a key not there.</summary>
        public string Say(string key, string lang = null)
        {
            if (!_words.TryGetValue(key, out string[] both)) throw new System.Collections.Generic.KeyNotFoundException("story words: no " + key);
            return (lang ?? Hacs.Game.GameWords.GetLang()) == "zh" ? both[1] : both[0];
        }
    }
}
