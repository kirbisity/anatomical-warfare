using System;
using UnityEngine;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// One pooled source of the sound (HacsAudio's): an AudioSource with its low-pass, and the take's envelope applied to the sample on the audio
    /// thread (sampled.js playSample: from the start at its peak, or risen to it from a thousandth over the fade-in; held; then fallen by a
    /// thousand (60 dB) exponentially over the fade, to its stop). The source is scheduled on the DSP clock (PlayScheduled), so a take starts on
    /// its sample whatever the frame rate; the envelope reads the same clock. Never destroyed while the sound plays: rented again once free.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class HacsAudioVoice : MonoBehaviour
    {
        public AudioSource Source;
        public AudioLowPassFilter Low;
        /// <summary>Steam Audio's source component on it (the package present), else null.</summary>
        public Behaviour Steam;
        /// <summary>The DSP time from which it is free again (its stop and a margin).</summary>
        public double Free;
        /// <summary>The chain it plays on (the cutoff, the sends are looked at again while it plays), and its own low-pass (Hz, NaN none).</summary>
        public AudioChain Chain;
        public double Lowpass = double.NaN;
        /// <summary>A bed's or a sting's: not an envelope's (its gain is the source's volume).</summary>
        public bool Plain;

        // The envelope (written on the main thread before the source is scheduled; read on the audio thread).
        private double _start, _riseEnd, _fadeAt, _end, _peak;
        private bool _rise;
        private volatile bool _armed;
        private double _period = 1.0 / 48000;

        /// <summary>A new source under `parent`: 3D, no roll-off of its own (the page's level at the ear has the distance in it), no Doppler.</summary>
        public static HacsAudioVoice Make(Transform parent, string name, AnimationCurve flat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.dopplerLevel = 0;
            source.spread = 0;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, flat);
            source.minDistance = 1;
            source.maxDistance = 10000;
            var low = go.AddComponent<AudioLowPassFilter>();
            low.lowpassResonanceQ = 1;
            low.cutoffFrequency = 22000;
            low.enabled = false;
            var voice = go.AddComponent<HacsAudioVoice>();
            voice.Source = source;
            voice.Low = low;
            voice._period = 1.0 / Math.Max(1, AudioSettings.outputSampleRate);
            return voice;
        }

        /// <summary>
        /// The envelope of a take from `start` (DSP s): risen from a thousandth of `peak` to it by `riseEnd` (if after `start`), held to `fadeAt`,
        /// fallen to a thousandth of it at `end`.
        /// </summary>
        public void Arm(double start, double riseEnd, double fadeAt, double end, double peak)
        {
            _armed = false;
            _start = start;
            _rise = riseEnd > start;
            _riseEnd = _rise ? riseEnd : start;
            _fadeAt = Math.Max(_riseEnd, fadeAt);
            _end = Math.Max(_fadeAt + 1e-6, end);
            _peak = peak;
            _period = 1.0 / Math.Max(1, AudioSettings.outputSampleRate);
            Plain = false;
            _armed = true;
        }

        /// <summary>No envelope: the source as it is (a bed, a sting).</summary>
        public void Disarm()
        {
            _armed = false;
            Plain = true;
        }

        /// <summary>The envelope's gain at DSP time `t`.</summary>
        public double GainAt(double t)
        {
            if (t < _start) return 0;
            if (_rise && t < _riseEnd) return _peak * 0.001 * Math.Pow(1000, (t - _start) / (_riseEnd - _start));
            if (t < _fadeAt) return _peak;
            if (t < _end) return _peak * Math.Pow(0.001, (t - _fadeAt) / (_end - _fadeAt));
            return _peak * 0.001;
        }

        // The audio thread: each sample times the envelope, a segment at a time (one Pow at each segment's start, a product a sample after).
        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_armed || channels <= 0) return;
            double dt = _period;
            double t = AudioSettings.dspTime;
            int frames = data.Length / channels;
            int i = 0;
            while (i < frames)
            {
                double now = t + i * dt;
                double gain, step, until;
                if (now < _start) { gain = 0; step = 1; until = _start; }
                else if (_rise && now < _riseEnd) { gain = GainAt(now); step = Math.Pow(1000, dt / (_riseEnd - _start)); until = _riseEnd; }
                else if (now < _fadeAt) { gain = _peak; step = 1; until = _fadeAt; }
                else if (now < _end) { gain = GainAt(now); step = Math.Pow(0.001, dt / (_end - _fadeAt)); until = _end; }
                else { gain = _peak * 0.001; step = 1; until = double.MaxValue; }
                int count = until >= double.MaxValue ? frames - i : (int)Math.Min(frames - i, Math.Max(1, Math.Ceiling((until - now) / dt)));
                for (int n = 0; n < count; n++, i++)
                {
                    float g = (float)gain;
                    int at = i * channels;
                    for (int c = 0; c < channels; c++) data[at + c] *= g;
                    gain *= step;
                }
            }
        }
    }
}
