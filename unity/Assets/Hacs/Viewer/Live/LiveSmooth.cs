using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The live playhead moved at the display's rate between the simulation's answers (lane smooth-near). The plain playhead
    /// (<see cref="LiveJsFrames.DrawAt"/>: newest − 1 + since, the page's one frame of latency) moves only when a tick's answer comes: with a sim
    /// that answers every display frame (a duel) that is every frame, but a big battle's tick takes longer than a frame, so the picture held still
    /// for two or three frames and then jumped, and the men moved at the sim's answer rate however fast the screen drew.
    /// <para>Here the playhead runs on by real time between answers (the share of real time the sim is keeping, <see cref="Keep"/>), drawn
    /// behind the newest frame by the stretch the answers have lately left it to run (<see cref="Lead"/>), so it reaches the newest frame about as
    /// the next answer comes, and it is never drawn past the newest frame. It eases to where it should be (<see cref="EaseSeconds"/>), never runs
    /// backwards, and jumps only when it is far off (<see cref="SnapFrames"/>: a new bout, a long stall). With an answer every display frame there is
    /// nothing to run on and the playhead is exactly the plain one.</para>
    /// <para>Pure C# (no Unity API): the watch runs it once a frame, the tests run it with made-up answers. Nothing is allocated per frame.</para>
    /// </summary>
    public sealed class LiveSmooth
    {
        /// <summary>Seconds the playhead takes to close most (1 − 1/e) of the gap to where it should be.</summary>
        public double EaseSeconds = 0.25;
        /// <summary>Frames off where it should be past which the playhead jumps there.</summary>
        public double SnapFrames = 45;
        /// <summary>Frames a second the lead falls back by once the answers come more often.</summary>
        public double LeadFallPerSecond = 3;
        /// <summary>
        /// The most frames the lead may grow to: a stall longer than this (a collection, a hitch) is a hold, not a lasting delay. Every frame of
        /// lead is a frame more from a key to the picture, so it stays small: a 510-man tick, cut by the budget at 45 ms, needs about 3.
        /// </summary>
        public double MostLead = 6;
        /// <summary>The share of a new reading of the sim's keep-up taken each answer.</summary>
        public double KeepShare = 0.3;

        /// <summary>The playhead (fractional frame) the last <see cref="Frame"/> gave; −1 before any.</summary>
        public double At { get; private set; } = -1;
        /// <summary>The frames behind the newest answer the playhead is kept, beyond the page's one (the stretch it ran on between the last answers).</summary>
        public double Lead { get; private set; }
        /// <summary>The share of real time (at the asked speed) the sim's answers have lately carried: 1 when it keeps up, below when its budget cuts.</summary>
        public double Keep { get; private set; } = 1;

        // ---- the counts for a proof (since the last ResetCounts)
        /// <summary>Display frames; frames the playhead moved; frames an answer came; frames the playhead was held at the newest frame (the sim too slow even for the lead).</summary>
        public long Frames, Moved, Answers, Held;
        /// <summary>The lead summed over the frames (its mean: <see cref="LeadSum"/> / <see cref="Frames"/>).</summary>
        public double LeadSum;

        private bool _going;
        private int _statuses, _newest;
        private double _game, _ran, _asked;

        /// <summary>Begin again (a new bout): the next frame takes the plain playhead.</summary>
        public void Reset()
        {
            _going = false;
            At = -1;
            Lead = 0;
            Keep = 1;
        }

        public void ResetCounts()
        {
            Frames = Moved = Answers = Held = 0;
            LeadSum = 0;
        }

        /// <summary>
        /// One display frame: <paramref name="dt"/> its real seconds, <paramref name="rate"/> the frames a real second the fight is asked to go
        /// (the speed with its pace over the frame's seconds; 0 paused), <paramref name="statuses"/> the answers come so far, <paramref name="newest"/>
        /// the newest frame there is and <paramref name="since"/> the last answer's share of a step past it. Returns the frame to draw (−1: none yet).
        /// </summary>
        public double Frame(double dt, double rate, int statuses, int newest, double since)
        {
            if (newest < 0) { _going = false; At = -1; return At; }
            if (!(dt > 0)) dt = 0;
            if (!(rate > 0)) rate = 0;
            double plain = Clamp(newest - 1 + since, 0, newest);
            Frames++;
            if (!_going || newest < _newest)
            {
                _going = true;
                _statuses = statuses;
                _newest = newest;
                _game = newest + since;
                _ran = 0;
                _asked = 0;
                Lead = 0;
                Keep = 1;
                At = plain;
                return At;
            }
            if (statuses != _statuses)
            {
                Answers++;
                double game = newest + since;
                // (what the answers carried against what was asked meanwhile: below 1 the sim's budget cut the time)
                if (_asked > 1e-9) Keep += (Clamp((game - _game) / _asked, 0.05, 1) - Keep) * KeepShare;
                // (the stretch the playhead had to run on from the last answer to this one: the lead from now on, unless it was longer before)
                if (_ran > Lead) Lead = Math.Min(MostLead, _ran);
                _statuses = statuses;
                _game = game;
                _ran = 0;
                _asked = 0;
            }
            else _ran += rate * Keep * dt;
            _newest = newest;
            _asked += rate * dt;
            Lead = Math.Max(0, Lead - LeadFallPerSecond * dt);
            LeadSum += Lead;

            double goal = Clamp(_game - 1 - Lead + _ran, 0, newest);
            if (At > newest) At = newest;
            double next;
            if (Lead <= 0 && _ran <= 0) next = plain;   // (an answer this frame and no lead: the plain playhead, exactly as before)
            else
            {
                double ahead = At + rate * Keep * dt;
                double off = goal - ahead;
                next = Math.Abs(off) > SnapFrames ? goal : ahead + off * (1 - Math.Exp(-dt / Math.Max(1e-6, EaseSeconds)));
                if (next < At && At - next <= SnapFrames) next = At;   // (never backwards, but for a jump)
            }
            if (next >= newest)
            {
                if (next > newest || At < newest) Held++;
                next = newest;
            }
            if (next != At) Moved++;
            At = next;
            return At;
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
