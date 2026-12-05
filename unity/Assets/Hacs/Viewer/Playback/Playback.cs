using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The playhead: a time in seconds into a fight, advanced by real time times a speed, paused, stepped by a frame, set by a scrub bar.
    /// Plain C#, so it can be tested without a scene.
    /// </summary>
    public sealed class Playback
    {
        public static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f, 4f };

        public float FrameSeconds { get; private set; } = 1f / 60f;
        public int FrameCount { get; private set; } = 1;
        public bool Playing { get; set; } = true;
        public bool Loop { get; set; }
        public float Speed { get; private set; } = 1f;

        /// <summary>Seconds into the fight, 0 to <see cref="Duration"/>.</summary>
        public float Time { get; private set; }

        public float Duration => (FrameCount - 1) * FrameSeconds;

        /// <summary>The frame at or before the playhead, and how far (0..1) the playhead is to the next.</summary>
        public int Frame => Math.Min(FrameCount - 1, (int)(Time / FrameSeconds + 1e-3f));
        public float Fraction
        {
            get
            {
                if (Frame >= FrameCount - 1) return 0f;
                float f = Math.Clamp(Time / FrameSeconds - Frame, 0f, 1f);
                return f < 1e-3f ? 0f : f;
            }
        }

        public void Open(int frameCount, float frameSeconds)
        {
            FrameCount = Math.Max(1, frameCount);
            FrameSeconds = frameSeconds;
            Time = 0;
            Playing = true;
        }

        /// <summary>A live source has more frames now: the playhead stays.</summary>
        public void Extend(int frameCount) => FrameCount = Math.Max(FrameCount, frameCount);

        public void SetSpeed(float speed) => Speed = Math.Clamp(speed, Speeds[0], Speeds[^1]);

        /// <summary>The next speed in 0.25x..4x (or the first after the last).</summary>
        public void CycleSpeed()
        {
            int at = Array.FindIndex(Speeds, s => Math.Abs(s - Speed) < 1e-4f);
            SetSpeed(Speeds[(at + 1) % Speeds.Length]);
        }

        /// <summary>The playhead moved by <paramref name="seconds"/> of real time (at the speed), if playing. Stops at the end, or wraps if looping.</summary>
        public void Advance(float seconds)
        {
            if (!Playing) return;
            Time += seconds * Speed;
            if (Time >= Duration)
            {
                if (Loop && Duration > 0) Time %= Duration;
                else { Time = Duration; Playing = false; }
            }
        }

        public void Seek(float seconds) => Time = Math.Clamp(seconds, 0f, Duration);

        public void SeekFrame(int frame) => Seek(frame * FrameSeconds);

        /// <summary>One frame forward (or back with a negative count), pausing.</summary>
        public void Step(int frames)
        {
            Playing = false;
            SeekFrame(Math.Clamp(Frame + frames + (Fraction > 0 && frames < 0 ? 1 : 0), 0, FrameCount - 1));
        }

        public void Restart()
        {
            Time = 0;
            Playing = true;
        }
    }
}
