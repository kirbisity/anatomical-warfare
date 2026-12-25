using System.Collections.Generic;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// What a fight was heard as, kept with its frames (Unity's own): every sound event by the fight's moment, and the men as the sound reads them a few times a second, so that a fight watched
    /// again is heard again. Kept for a fight whose frames are all kept (LiveJsFrames.Whole), and let go with it.
    /// </summary>
    public sealed class SoundMemory
    {
        /// <summary>The men are kept this often (s): their breath and their places for a cry, not their steps, which are events.</summary>
        public const double MenEvery = 0.1;

        private readonly struct Heard { public readonly double At; public readonly SoundEvent Event; public Heard(double at, SoundEvent e) { At = at; Event = e; } }
        private sealed class Men { public double At; public AudioFighter[] All; }

        private readonly List<Heard> _events = new List<Heard>();
        private readonly List<Men> _men = new List<Men>();

        public int Count => _events.Count;

        public void Clear() { _events.Clear(); _men.Clear(); }

        /// <summary>
        /// What one packet told, come with the frame of the fight's moment <paramref name="at"/> (s): its events from <paramref name="first"/> on, each by its own time before the packet's
        /// (<paramref name="time"/>, the simulation's clock), and the men.
        /// </summary>
        public void Add(double at, double time, List<SoundEvent> events, int first, List<AudioFighter> men)
        {
            for (int i = first; i < events.Count; i++)
            {
                double before = time - events[i].T, when = before > 0 && before < 1 ? at - before : at;
                // (in the order of their time: a packet's may be told a little out of it)
                int to = _events.Count;
                while (to > 0 && _events[to - 1].At > when) to--;
                _events.Insert(to, new Heard(when, events[i]));
            }
            if (_men.Count > 0 && at - _men[_men.Count - 1].At < MenEvery) return;
            var all = new AudioFighter[men.Count];
            for (int i = 0; i < all.Length; i++) all[i] = men[i].Copy();
            _men.Add(new Men { At = at, All = all });
        }

        /// <summary>The events after <paramref name="from"/> and up to <paramref name="to"/> (s), added to <paramref name="into"/> as they were told.</summary>
        public void Between(double from, double to, List<SoundEvent> into)
        {
            int low = 0, high = _events.Count;
            while (low < high) { int middle = (low + high) / 2; if (_events[middle].At <= from) low = middle + 1; else high = middle; }
            for (; low < _events.Count && _events[low].At <= to; low++) into.Add(_events[low].Event);
        }

        /// <summary>The men as they were at <paramref name="at"/> (s): the last kept by then.</summary>
        public void MenAt(double at, List<AudioFighter> into)
        {
            into.Clear();
            int low = 0, high = _men.Count;
            while (low < high) { int middle = (low + high) / 2; if (_men[middle].At <= at) low = middle + 1; else high = middle; }
            if (_men.Count > 0) into.AddRange(_men[low > 0 ? low - 1 : 0].All);
        }
    }
}
