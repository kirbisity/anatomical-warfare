using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// The takes as the page decodes them (Play/Resources/HacsAudioTakes.json, made by unity/Tools~/audio/cues.mjs --takes: every sample decoded at
    /// 48 kHz by ffmpeg as the browser's decodeAudioData does, its length, its first loud sample, and a loop's level over its period). The live
    /// game's bank picks from it, so a take's length and transient are the page's to the sample whatever Unity's own decoder makes of the file
    /// (a Vorbis clip may be a few samples off): the decisions stay the page's. The same table made the cue golden.
    /// </summary>
    public sealed class TakeTable : ITakeSource
    {
        private struct Entry
        {
            public int Length, First;
            public double Rms;
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();

        /// <summary>The rate the table was decoded at (Hz).</summary>
        public int SampleRate { get; private set; } = 48000;

        public int Count => _entries.Count;

        /// <summary>The table from its JSON ({ sampleRate, takes: { name: { length, first, rms? } } }).</summary>
        public static TakeTable Parse(string json)
        {
            AudioJson root = AudioJson.Parse(json);
            var table = new TakeTable { SampleRate = root.Int("sampleRate", 48000) };
            AudioJson takes = root["takes"];
            if (takes?.Fields == null) throw new FormatException("the takes table has no takes");
            foreach (KeyValuePair<string, AudioJson> take in takes.Fields)
                table._entries[take.Key] = new Entry { Length = take.Value.Int("length", 0), First = take.Value.Int("first", 0), Rms = take.Value.Num("rms") };
            return table;
        }

        /// <summary>A take the game made itself (its length in seconds), to be found as the recorded ones are.</summary>
        public void Put(string name, double seconds) => _entries[name] = new Entry { Length = (int)Math.Round(seconds * SampleRate), First = 0, Rms = double.NaN };

        public bool Has(string name) => _entries.ContainsKey(name);

        public bool TryTake(string name, out TakeInfo take)
        {
            if (name != null && _entries.TryGetValue(name, out Entry entry) && entry.Length > 0)
            {
                take = TakeInfo.Of(entry.Length, entry.First, SampleRate);
                return true;
            }
            take = default;
            return false;
        }

        /// <summary>A loop's level (samples.js loopRms: the RMS of its period, first channel), or NaN where the table has none.</summary>
        public double LoopRms(string file) => file != null && _entries.TryGetValue(file, out Entry entry) ? entry.Rms : double.NaN;

        /// <summary>
        /// The beds' matches as the page sets them once a loop has decoded (ambience.js RECORDED: the synth bed's RMS ÷ the loop's, trim 0 dB), and
        /// which beds have a loop at all (one with none would play the page's synth bed: not ported, so it stays silent).
        /// </summary>
        public void MatchBeds(HacsAudioDirector director)
        {
            for (int bed = 0; bed < AmbiencePlan.Beds.Length; bed++)
            {
                double rms = LoopRms(AmbiencePlan.BedFiles[bed]);
                bool recorded = !double.IsNaN(rms);
                director.BedRecorded[bed] = recorded;
                director.BedMatch[bed] = recorded ? AmbiencePlan.SynthBedRms[bed] / Math.Max(1e-6, rms) : 1;
            }
        }
    }
}
