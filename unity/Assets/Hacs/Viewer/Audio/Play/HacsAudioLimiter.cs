using System;
using UnityEngine;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// The page's limiter on the whole mix (engine.js build: a DynamicsCompressor, threshold -10 dB, knee 8 dB, ratio 12, attack 2 ms, release
    /// 250 ms), on the listener's object (a filter there is the final mix's). The Web Audio compressor raises its output by its own make-up gain
    /// (the curve's loss at full scale, to the power 0.6: about +5.5 dB here), so the page's quiet sounds are that much louder than their gains;
    /// this keeps it, so a take at the page's gain is as loud as the page plays it. Its knee is the usual soft one, not Chromium's own curve.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class HacsAudioLimiter : MonoBehaviour
    {
        public const float Threshold = -10, Knee = 8, Ratio = 12, Attack = 0.002f, Release = 0.25f;

        /// <summary>The make-up gain (linear): the static curve's loss at 0 dBFS, to the power 0.6 (the Web Audio spec's).</summary>
        public static readonly float Makeup = (float)Math.Pow(Math.Pow(10, -CurveLoss(0) / 20), 0.6);

        private float _reduction; // dB, ≥ 0
        private float _attack, _release;
        private volatile bool _on = true;

        public bool On { get => _on; set => _on = value; }

        private void Awake() => Rates();

        private void Rates()
        {
            float rate = Mathf.Max(1, AudioSettings.outputSampleRate);
            _attack = 1 - Mathf.Exp(-1 / (Attack * rate));
            _release = 1 - Mathf.Exp(-1 / (Release * rate));
        }

        /// <summary>How many dB the soft-knee curve takes off a level of `db` dBFS.</summary>
        public static float CurveLoss(float db)
        {
            float over = db - Threshold;
            if (2 * over < -Knee) return 0;
            if (2 * Math.Abs(over) <= Knee)
            {
                float into = over + Knee / 2;
                return -(1 / Ratio - 1) * into * into / (2 * Knee);
            }
            return over - over / Ratio;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_on || channels <= 0) return;
            int frames = data.Length / channels;
            for (int i = 0; i < frames; i++)
            {
                int at = i * channels;
                float peak = 0;
                for (int c = 0; c < channels; c++) peak = Math.Max(peak, Math.Abs(data[at + c]));
                float target = peak > 1e-6f ? CurveLoss(20 * (float)Math.Log10(peak)) : 0;
                _reduction += (target - _reduction) * (target > _reduction ? _attack : _release);
                float gain = Makeup * (float)Math.Pow(10, -_reduction / 20);
                for (int c = 0; c < channels; c++) data[at + c] *= gain;
            }
        }
    }
}
