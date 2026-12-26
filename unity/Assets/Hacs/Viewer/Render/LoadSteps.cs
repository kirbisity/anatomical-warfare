using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;

namespace Hacs.Viewer
{
    /// <summary>
    /// A load done in steps, so that the picture (the loading card) goes on between them. What builds is written as an iterator: it yields the name of the piece it has just done, another
    /// iterator to be gone through at that place, or a Task to wait for. <see cref="Drain"/> goes through all of it at once (a bench, a test, a film, a bout begun again): the same path in
    /// the same order, so the same battle. <see cref="Run"/> goes on for some milliseconds and comes back. Main thread only.
    /// </summary>
    public sealed class LoadSteps
    {
        /// <summary>How long a frame may build (ms) while somebody watches a card; 0: nobody does, and a load is done in one go. The card sets it as it stands and clears it as it goes.</summary>
        public static double BudgetMs;

        /// <summary>Whether a step is being done now: what is half built is there for the builders alone, and for nobody else between two steps.</summary>
        public static bool Stepping { get; private set; }

        /// <summary>How much of the load under way is done, 0 to 1, by the weights of its marks (<see cref="Mark"/>); 1 with none under way.</summary>
        public static float Share { get; private set; } = 1f;

        /// <summary>The pieces done of whatever load since the game began: it grows while one goes on (who watches for a load that stands still reads it).</summary>
        public static int Pieces { get; private set; }

        /// <summary>The piece last done, of whatever load (the log's, for a long frame).</summary>
        public static string LastPiece { get; private set; }

        private readonly Stack<IEnumerator> _at = new Stack<IEnumerator>();
        private Task _wait;

        /// <summary>The pieces done, the last one's name, the longest one and its name (ms).</summary>
        public int Done { get; private set; }
        public string Last { get; private set; }
        public double Longest { get; private set; }
        public string LongestName { get; private set; }

        public LoadSteps(IEnumerator all)
        {
            _at.Push(all);
            // (one gone through at once within another's step is a part of that one: the share is the outer one's)
            _inner = Stepping;
            if (_inner) return;
            Share = 0f;
            // (workers still at a load that was left: they come to their end before another begins)
            if (_left != null && !_left.IsCompleted) _wait = _left;
            _left = null;
        }

        private static Task _left;
        private readonly bool _inner;

        public bool Over => _at.Count == 0;

        /// <summary>A builder's word that so much of the whole load is behind it.</summary>
        public static void Mark(float share) { if (share > Share) Share = Math.Min(1f, share); }

        public static void Drain(IEnumerator all)
        {
            var steps = new LoadSteps(all);
            while (!steps.Over) steps.Step(true);
        }

        /// <summary>Goes on for <paramref name="ms"/>, at least one step. True: all is done.</summary>
        public bool Run(double ms)
        {
            long began = Stopwatch.GetTimestamp();
            while (_at.Count > 0)
            {
                if (_wait != null && !_wait.IsCompleted)
                {
                    // (what is left of the frame's time is given to the workers: frames of the card drawn as fast as they go would only take their cores)
                    int rest = (int)(ms - (Stopwatch.GetTimestamp() - began) * 1000.0 / Stopwatch.Frequency);
                    if (rest <= 0 || Task.WaitAny(new[] { _wait }, rest) < 0) return false;
                }
                Step(false);
                if ((Stopwatch.GetTimestamp() - began) * 1000.0 / Stopwatch.Frequency >= ms) break;
            }
            return _at.Count == 0;
        }

        /// <summary>All that is left, now.</summary>
        public void Finish() { while (_at.Count > 0) Step(true); }

        /// <summary>Leaves off. The iterators' own <c>using</c> and <c>finally</c> run, the innermost first; what stands is its owners' to take down.</summary>
        public void Abandon()
        {
            // (whoever leaves does not wait for the workers: they read the fight's records alone, come to their end by themselves, and the next load waits for them)
            if (_wait != null) _left = _wait.ContinueWith(done => { _ = done.Exception; });
            _wait = null;
            while (_at.Count > 0) (_at.Pop() as IDisposable)?.Dispose();
            if (!_inner) Share = 1f;
        }

        private void Step(bool patient)
        {
            bool was = Stepping;
            Stepping = true;
            long began = Stopwatch.GetTimestamp();
            try
            {
                if (_wait != null)
                {
                    Task done = _wait;
                    _wait = null;
                    done.GetAwaiter().GetResult();
                }
                IEnumerator top = _at.Peek();
                if (!top.MoveNext())
                {
                    _at.Pop();
                    if (_at.Count == 0 && !_inner) Share = 1f;
                    return;
                }
                if (top.Current is IEnumerator inner) { _at.Push(inner); return; }
                if (top.Current is Task task)
                {
                    if (patient) task.GetAwaiter().GetResult(); else _wait = task;
                    return;
                }
                Done++;
                Pieces++;
                Last = top.Current as string;
                LastPiece = Last;
            }
            finally
            {
                Stepping = was;
                double ms = (Stopwatch.GetTimestamp() - began) * 1000.0 / Stopwatch.Frequency;
                if (ms > Longest) { Longest = ms; LongestName = Last; }
            }
        }

        /// <summary>Where it is, for the log of one that failed.</summary>
        public string Where() => "after " + Done + " steps, the last one done: " + (Last ?? "none");

        public string Summary() => Done + " steps, the longest " + Longest.ToString("0", CultureInfo.InvariantCulture) + " ms (" + LongestName + ")";
    }
}
