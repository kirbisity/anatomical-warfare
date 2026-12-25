using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Audio
{
    /// <summary>Where a decision draws its die (the page's Math.random call sites the cue golden writes down, in order).</summary>
    public enum AudioDiceSite
    {
        /// <summary>cries.js tick: a cry's chance, its pitch, its delay.</summary>
        Cries,
        /// <summary>cries.js memory: a man first seen, when he would first moan and cry in fear.</summary>
        CriesMemory,
        /// <summary>sfx/sampled.js samplePlan's jitter: a take's pitch.</summary>
        Jitter,
        /// <summary>samples.js pick: which take of a set.</summary>
        Pick,
        /// <summary>engine.js breathe: a breather's first breath.</summary>
        Breathe,
        /// <summary>ambience.js update: a bird's wait, bearing, distance, height and pitch.</summary>
        Ambience,
    }

    /// <summary>The dice the sound's decisions draw (the page's Math.random): 0 ≤ x &lt; 1.</summary>
    public interface IAudioDice
    {
        double Next(AudioDiceSite site);
    }

    /// <summary>mulberry32, seeded: the live game's dice (the cue golden's stream, cues.mjs mulberry32).</summary>
    public sealed class Mulberry32Dice : IAudioDice
    {
        private uint _a;

        public Mulberry32Dice(uint seed) { _a = seed; }

        public double Next(AudioDiceSite site)
        {
            unchecked
            {
                _a += 0x6d2b79f5u;
                uint t = _a;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }

    /// <summary>A decoded take: its length (s) and where its first sound is (samples.js transientStart: s from the start).</summary>
    public struct TakeInfo
    {
        public double Duration, Offset;

        /// <summary>A take from its decoded samples' count and first loud sample (samples.js transientStart: the first within 24 dB of the peak, less 1 ms).</summary>
        public static TakeInfo Of(int length, int first, int sampleRate) => new TakeInfo { Duration = (double)length / sampleRate, Offset = Math.Max(0, (double)first / sampleRate - 0.001) };
    }

    /// <summary>The takes the bank has (decoded and ready): the page's bank picks only among those.</summary>
    public interface ITakeSource
    {
        bool TryTake(string name, out TakeInfo take);
    }

    /// <summary>
    /// The recorded takes (src/audio/samples.js): each set's files, the rarer takes' weights, and the bank's pick (never the same take twice in a
    /// row where the set has more than one). Its dice are site Pick.
    /// </summary>
    public sealed class SampleBank
    {
        /// <summary>Takes struck out by whoever listened ("embers-3"; numbers as unity/Docs~/story-sounds.md lists them): never loaded, never played. A set with none left falls back as one the game never had.</summary>
        public static readonly HashSet<string> Struck = new HashSet<string> { };
        public static readonly Dictionary<string, string[]> Sets = BuildSets();

        /// <summary>The stories' own takes and loops: not loaded at the start as the others are, only while a story is open (HacsAudioClips.OpenStory).</summary>
        public static readonly HashSet<string> StoryFiles = BuildStoryFiles();
        private static readonly HashSet<string> HalfWeight = new HashSet<string>
        {
            "voice-female-hurt-5", "voice-female-hurt-6", "voice-female-scream-4", "voice-female-scream-5", "voice-female-scream-6", "voice-female-fear-3", "voice-female-dying-3",
            "voice-male-hurt-8", "voice-male-hurt-9", "voice-male-hurt-10", "voice-male-scream-4", "voice-male-scream-5", "voice-male-scream-6", "voice-male-dying-3", "voice-male-dying-4",
        };

        /// <summary>The ambience loops (samples.js AMBIENCE_LOOPS): file, period (s) and lead (s before the period starts).</summary>
        public static readonly (string Bed, string File, double Seconds, double Lead)[] Loops =
        {
            ("rain", "loop-rain", 9.24, 0.25), ("wind", "loop-wind", 12.5, 0.25), ("market", "loop-market", 17, 0.25), ("surf", "loop-surf", 9, 0.25),
            ("crowd", "loop-crowd", 16, 0.25), ("roof", "loop-roof", 7, 0.25), ("flow", "loop-stream", 4.5, 0.25), ("sewer", "loop-sewer", 12, 0.25), ("hum", "loop-hum", 4.5, 0.25),
            // the stories' own (unity/Docs~/story-sounds.md)
            ("torch", "loop-torch", 9, 0.25), ("ruinwind", "loop-ruinwind", 18, 0.25), ("ruinhowl", "loop-ruinhowl", 16, 0.25), ("woodcreak", "loop-woodcreak", 18, 0.25),
        };

        private readonly ITakeSource _takes;
        private readonly IAudioDice _dice;
        private readonly Dictionary<string, string> _lastOf = new Dictionary<string, string>();
        private readonly List<string> _names = new List<string>();

        public SampleBank(ITakeSource takes, IAudioDice dice)
        {
            _takes = takes;
            _dice = dice;
        }

        public void Reset() => _lastOf.Clear();

        public static double WeightOf(string name) => HalfWeight.Contains(name) ? 0.5 : 1;

        /// <summary>samples.js pickTake: a take of `names` by weight at `random`, not `last` where there is another.</summary>
        public static string PickTake(List<string> names, double random, string last)
        {
            bool skipLast = names.Count > 1 && last != null;
            double total = 0;
            foreach (string name in names) if (!(skipLast && name == last)) total += WeightOf(name);
            double left = random * total;
            string lastInPool = null;
            foreach (string name in names)
            {
                if (skipLast && name == last) continue;
                lastInPool = name;
                if ((left -= WeightOf(name)) < 0) return name;
            }
            return lastInPool;
        }

        /// <summary>One take by its own name, or false.</summary>
        public bool Take(string name, out TakeInfo take) => _takes.TryTake(name, out take);

        /// <summary>samples.js bank.pick: a take of the set (a die only where the set has a take ready), or false.</summary>
        public bool Pick(string set, out string name, out TakeInfo take)
        {
            name = null;
            take = default;
            if (set == null || !Sets.TryGetValue(set, out string[] files)) return false;
            _names.Clear();
            foreach (string file in files) if (_takes.TryTake(file, out _)) _names.Add(file);
            if (_names.Count == 0) return false;
            _lastOf.TryGetValue(set, out string last);
            name = PickTake(_names, _dice.Next(AudioDiceSite.Pick), last);
            _lastOf[set] = name;
            _takes.TryTake(name, out take);
            return true;
        }

        /// <summary>The stories' own recordings, on no page (unity/Docs~/story-sounds.md says where each is from; story-sounds.mjs lists them): the set and its takes.</summary>
        private static (string Set, int Count)[] StorySets => new[]
        {
            ("step-snow-walk", 8), ("step-snow-run", 6), ("step-snow-creep", 6), ("step-snow-heavy", 6), ("floor-creak", 9), ("mat", 4),
            ("straw-stab", 4), ("door-paper", 4), ("door-break", 4), ("embers", 6), ("beam", 4), ("snowfall", 3),
            ("shutter", 5), ("breath-fear-male", 5), ("breath-fear-female", 5), ("breath-hold-male", 4), ("breath-hold-female", 4), ("gasp-male", 3),
            ("gasp-female", 3), ("breath-mask", 5), ("cough", 8), ("snore", 6), ("churchbell", 1), ("raven", 5),
            ("crow", 3), ("wings", 2), ("gull", 3), ("hammer", 4), ("pen", 1), ("dog", 3),
            ("slab", 1), ("torch-swing", 4), ("ice", 4), ("raven-rise", 2), ("psalm", 1),
        };

        /// <summary>Men's words in the stories, and a horn on a beam, for which there is no recording yet. One is taken up by its name alone: samples/talk-ja-1.mp3, -2 ... (then unity/Tools~/audio/story-sounds.mjs, which lists the files).</summary>
        public static readonly string[] Voices = { "talk-ja", "shout-ja", "talk-scots", "shout-scots", "horn-scrape" };

        /// <summary>The voices whose takes are there now, made sets of their own (called when a story opens).</summary>
        public static void FindVoices(ITakeSource takes)
        {
            foreach (string set in Voices)
            {
                var names = new List<string>();
                for (int i = 1; takes.TryTake(set + "-" + i, out _); i++) if (!Struck.Contains(set + "-" + i)) names.Add(set + "-" + i);
                if (names.Count == 0) continue;
                Sets[set] = names.ToArray();
                StoryFiles.UnionWith(names);
            }
        }

        private static HashSet<string> BuildStoryFiles()
        {
            var files = new HashSet<string> { "loop-torch", "loop-ruinwind", "loop-ruinhowl", "loop-woodcreak" };
            foreach (var (set, _) in StorySets) if (Sets.TryGetValue(set, out string[] takes)) files.UnionWith(takes);
            return files;
        }

        private static Dictionary<string, string[]> BuildSets()
        {
            var sets = new Dictionary<string, string[]>();
            void Add(string set, params string[] names) => sets[set] = names;
            void Count(string set, int count, string prefix = null)
            {
                var names = new List<string>();
                for (int i = 0; i < count; i++) if (!Struck.Contains((prefix ?? set) + "-" + (i + 1))) names.Add((prefix ?? set) + "-" + (i + 1));
                if (names.Count > 0) sets[set] = names.ToArray();
            }
            Count("clash", 8);
            Count("slice", 2);
            Count("gore", 4);
            Count("bonehit", 4);
            Count("bones", 6);
            Count("break", 3);
            Count("armourstep", 14);
            Count("lamellarstep", 5);
            Count("mailstep", 8);
            Count("deflect", 1);
            Count("bigdeflect", 1);
            Count("mortal", 1);
            Count("clatter", 1);
            Count("maceswing", 1);
            Count("gunshot", 2);
            Count("step-stone-walk", 5);
            Count("step-stone-run", 4);
            Count("step-grass-walk", 3);
            Count("step-grass-run", 2);
            Count("step-mud", 3);
            Count("step-water", 6);
            Count("hoof-soft", 9);
            Count("hoof-stone", 4);
            Count("neigh", 1);
            Count("step-heel", 6);
            Count("helmet", 1);
            Count("woodshield", 1);
            Count("hafthit", 4);
            Count("haftslide", 3);
            Count("punch", 7);
            Count("fistswing", 5);
            Count("thunder", 4);
            Count("thunder-far", 2);
            Count("bird", 5);
            Count("drip", 1);
            Count("bodyfall", 5);
            Count("whip", 1);
            Count("door-creak", 2);
            Count("door-slam", 1);
            Count("bow", 1);
            Count("crossbow", 1);
            Count("crossbow-latch", 1);
            Count("crossbow-crank", 1);
            Count("portcullis-chain", 1);
            Count("portcullis-slam", 1);
            Count("mail", 3);
            Count("stab", 3);
            Count("platepunch", 4);
            Count("lamellar", 3);
            Count("bladeswing", 4);
            Add("shieldclang", "helmet-1", "break-1", "break-3");
            Count("shock", 3);
            Count("chain", 3);
            Count("shackle", 3);
            Count("breath-male-in", 3);
            Count("breath-male-out", 3);
            Count("breath-female-in", 3);
            Count("breath-female-out", 3);
            Count("ui-tap", 2);
            Count("ui-chime", 1);
            Count("bowdraw", 3);
            foreach (var (sex, kinds) in new[]
            {
                ("male", new[] { ("hurt", 11), ("scream", 6), ("moan", 5), ("fear", 5), ("dying", 4), ("gag", 2), ("flee", 2) }),
                ("female", new[] { ("hurt", 8), ("scream", 6), ("moan", 6), ("fear", 4), ("dying", 3), ("gag", 2), ("flee", 2) }),
            })
            {
                foreach (var (kind, count) in kinds) Count("voice-" + sex + "-" + kind, count);
            }
            Count("firecall-zh", 3);
            Count("firecall-ja", 3);
            Count("firecall-en", 3);
            Count("firecall-zh-f", 1);
            Count("firecall-ja-f", 1);
            Count("firecall-en-f", 1);
            Count("banzai-solo", 1);
            Count("banzai-group", 1);
            Count("charge", 1);
            Count("grenade", 3);
            Count("flashbang", 3);
            Count("explosion-big", 1);
            Count("explosion-rumble", 1);
            Count("flame-start", 1);
            Count("flame-roar", 1);
            Count("flame-burn", 1);
            foreach (var (set, count) in StorySets) Count(set, count);
            return sets;
        }
    }
}
