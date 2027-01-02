using System;
using System.Collections.Generic;
using Hacs.Assets;
using UnityEngine;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// The sound's clips: the page's samples by name (GameAssets "samples/&lt;name&gt;", the same files, imported decompressed on load), each
    /// ambience loop's period cut out as a clip of its own (samples.js AMBIENCE_LOOPS: looped from its lead to its lead + period, so it loops
    /// with no seam, as the page's loopStart / loopEnd), the step's heel thud (the synth part beside a step's take: a low sine falling, made
    /// once) and the stings (music/cues.json's victory and defeat). Loaded a few a frame from the start (the page decodes its bank at its start),
    /// at once where one is wanted first.
    /// </summary>
    public sealed class HacsAudioClips
    {
        public const float ThudHz = 100;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, AudioClip> _periods = new Dictionary<string, AudioClip>();
        private readonly Queue<string> _toLoad = new Queue<string>();
        private readonly HashSet<string> _missing = new HashSet<string>();
        private AudioClip _thud;
        private AudioJson _music;

        /// <summary>Every set's takes and the beds' loops, queued to load; the stories' own wait for a story (<see cref="OpenStory"/>).</summary>
        public HacsAudioClips()
        {
            var seen = new HashSet<string>();
            foreach (string[] files in SampleBank.Sets.Values) foreach (string file in files) if (!SampleBank.StoryFiles.Contains(file) && seen.Add(file)) _toLoad.Enqueue(file);
            foreach (string file in AmbiencePlan.BedFiles) if (seen.Add(file)) _toLoad.Enqueue(file);
        }

        public int Loaded => _clips.Count;
        public int Waiting => _toLoad.Count;

        /// <summary>Load up to `count` of the queued clips (a frame's share).</summary>
        public void LoadSome(int count)
        {
            for (int i = 0; i < count && _toLoad.Count > 0; i++) Sample(_toLoad.Dequeue());
        }

        /// <summary>A story opens: its own takes and loops queued to load, a few a frame as the others were (one wanted sooner loads at once).</summary>
        public void OpenStory()
        {
            foreach (string file in SampleBank.StoryFiles) if (!_clips.ContainsKey(file) && !_toLoad.Contains(file)) _toLoad.Enqueue(file);
        }

        /// <summary>Whether every take of a set is loaded and can be played at once.</summary>
        public bool Ready(string set)
        {
            if (set == null || !SampleBank.Sets.TryGetValue(set, out string[] files)) return false;
            foreach (string file in files) if (!_clips.TryGetValue(file, out AudioClip clip) || clip == null || clip.loadState != AudioDataLoadState.Loaded) return false;
            return true;
        }

        /// <summary>The story is closed: what it had loaded, or was still to load, let go.</summary>
        public void CloseStory()
        {
            for (int left = _toLoad.Count; left > 0; left--)
            {
                string file = _toLoad.Dequeue();
                if (!SampleBank.StoryFiles.Contains(file)) _toLoad.Enqueue(file);
            }
            foreach (string file in SampleBank.StoryFiles)
            {
                _clips.TryGetValue(file, out AudioClip clip);
                if (_periods.TryGetValue(file, out AudioClip period) && period != null && period != clip) UnityEngine.Object.Destroy(period);
                _periods.Remove(file);
                if (clip != null) clip.UnloadAudioData();
                _clips.Remove(file);
            }
        }

        /// <summary>A sample's clip by its file name ("clash-1"), loaded now if it was not; null where the game has no such file.</summary>
        public AudioClip Sample(string name)
        {
            if (name == null) return null;
            if (_clips.TryGetValue(name, out AudioClip clip)) return clip;
            clip = Load("samples/" + name);
            _clips[name] = clip;
            return clip;
        }

        /// <summary>A clip of the game's own making, kept under that name as a sample is.</summary>
        public void Put(string name, float[] samples, int rate)
        {
            if (_clips.TryGetValue(name, out AudioClip had) && had != null) return;
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            _clips[name] = clip;
        }

        private AudioClip Load(string key)
        {
            try
            {
                if (!GameAssets.Has(key))
                {
                    if (_missing.Add(key)) Debug.LogWarning("[audio] the game has no " + key);
                    return null;
                }
                AudioClip clip = GameAssets.Audio(key);
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                return clip;
            }
            catch (Exception e)
            {
                if (_missing.Add(key)) Debug.LogWarning("[audio] " + key + " could not be loaded: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// A loop's period as a clip of its own (from `lead` s, `seconds` long), or the whole file where its samples cannot be read (a streamed
        /// clip): then it loops on its padding, as the page's never does.
        /// </summary>
        public AudioClip Period(string file, double lead, double seconds)
        {
            if (_periods.TryGetValue(file, out AudioClip period)) return period;
            AudioClip whole = Sample(file);
            period = whole;
            if (whole != null && whole.loadType == AudioClipLoadType.DecompressOnLoad && whole.LoadAudioData() && whole.loadState == AudioDataLoadState.Loaded)
            {
                int channels = whole.channels;
                int from = (int)Math.Floor(lead * whole.frequency);
                int length = Math.Min(whole.samples - from, (int)Math.Floor((lead + seconds) * whole.frequency) - from);
                if (from >= 0 && length > 0)
                {
                    var data = new float[length * channels];
                    if (whole.GetData(data, from))
                    {
                        period = AudioClip.Create(file + " period", length, channels, whole.frequency, false);
                        period.SetData(data, 0);
                    }
                }
            }
            _periods[file] = period;
            return period;
        }

        /// <summary>
        /// The heel's thud (step.js playStep's tone: a sine at the step's `thud` Hz falling to 0.7 of it): a second of a 100 Hz sine falling to 70 Hz
        /// over its first 0.15 s, played at the rate thud / 100; its envelope (the step's decay) is the voice's.
        /// </summary>
        public AudioClip Thud
        {
            get
            {
                if (_thud != null) return _thud;
                int rate = 48000;
                var data = new float[rate];
                double phase = 0;
                for (int i = 0; i < data.Length; i++)
                {
                    double t = (double)i / rate;
                    double hz = ThudHz * Math.Pow(0.7, Math.Min(t, 0.15) / 0.15);
                    phase += 2 * Math.PI * hz / rate;
                    data[i] = (float)Math.Sin(phase);
                }
                _thud = AudioClip.Create("step thud", data.Length, 1, rate, false);
                _thud.SetData(data, 0);
                return _thud;
            }
        }

        /// <summary>A sting's clip and its gain (music/cues.json: victory 0.861, defeat 0.603), or null.</summary>
        public AudioClip Sting(string moment, out float gain)
        {
            gain = 1;
            try
            {
                _music ??= AudioJson.Parse(GameAssets.Text("music/cues").text);
                AudioJson cue = _music["cues"]?[moment];
                if (cue == null) return null;
                gain = (float)cue.Num("gain", 1);
                string asset = cue.Str("asset") ?? "music/" + moment;
                if (_clips.TryGetValue(asset, out AudioClip known)) return known;
                AudioClip clip = Load(asset);
                _clips[asset] = clip;
                return clip;
            }
            catch (Exception e)
            {
                if (_missing.Add("music/" + moment)) Debug.LogWarning("[audio] the " + moment + " sting could not be loaded: " + e.Message);
                return null;
            }
        }
    }
}
