using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Hacs.Sim;

namespace Hacs.Viewer
{
    /// <summary>
    /// (w4o) The crowd heads made ahead. A template's head is still made at the latest in the first frame that draws one of its men (round 14), but
    /// from the first draw on, worker threads shape every template still waiting (its shape and hair cards, the same pure build), and each frame this
    /// thread turns the shaped ones into meshes within <see cref="CrowdAheadMs"/>. So when the camera turns onto men not drawn before, their heads are
    /// mostly made already and the frame no longer makes tens of them at once (the w4o long frames: 23 to 85 ms in Heads.MakeCrowd on custom500).
    /// </summary>
    public sealed partial class HeadRenderer
    {
        /// <summary>Whether the waiting crowd heads are made ahead, a few a frame (false: only at the first draw that shows them).</summary>
        public bool CrowdAhead = true;

        /// <summary>This thread's time a frame for the heads made ahead (ms); at least one is made a frame while any is ready.</summary>
        public static double CrowdAheadMs = 2;

        private CancellationTokenSource _ahead;
        private Task _aheadWork = Task.CompletedTask;
        private readonly ConcurrentQueue<(int Template, Pending Pending)> _shaped = new ConcurrentQueue<(int, Pending)>();
        private readonly Stopwatch _aheadClock = new Stopwatch();

        /// <summary>Starts the shaping of every waiting template on worker threads (half the cores, so the sim and the rest keep theirs).</summary>
        private void StartCrowdAhead()
        {
            var cancel = new CancellationTokenSource();
            _ahead = cancel;
            var work = new List<(int, Pending)>(_pending.Count);
            foreach (KeyValuePair<int, Pending> pair in _pending) work.Add((pair.Key, pair.Value));
            FaceData data = _data;
            _ = HairStyles.Keys; // (the styles' table made here, before the workers read it)
            var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2), CancellationToken = cancel.Token };
            ConcurrentQueue<(int, Pending)> shaped = _shaped;
            _aheadWork = Task.Run(() =>
            {
                try
                {
                    Parallel.For(0, work.Count, options, k =>
                    {
                        (int template, Pending p) = work[k];
                        if (p.Made || cancel.IsCancellationRequested) return;
                        using var shaping = MarkAheadShape.Auto();
                        FighterInfo of = p.Of;
                        HeadGeometry g = HeadGeometries.Build(data, p.Theirs, of.Body.Has(BodyRecord.Female), of.Body.Lengths[BodyRecord.HeadRadius], painted: true, drawn: true);
                        p.Theirs.KitCap?.TuckIn(g.Positions, g.Vertices, g.Radius);
                        p.Cards = HairCardsOf(g, p.Theirs);
                        p.Arrays = ArraysOf(g);
                        p.Geometry = g;
                        p.Ready = true;
                        if (!cancel.IsCancellationRequested) shaped.Enqueue((template, p));
                    });
                }
                catch (OperationCanceledException) { }
                catch (Exception e) { UnityEngine.Debug.LogWarning("[heads] the crowd heads made ahead stopped: " + e.Message); }
            });
        }

        /// <summary>Once a frame, after the drawn men's heads: the worker's shaped templates made into meshes, within the frame's time.</summary>
        private void CrowdAheadStep()
        {
            if (!CrowdAhead || _pending.Count == 0) return;
            if (_ahead == null) { StartCrowdAhead(); return; }
            _aheadClock.Restart();
            long t = LoadLap.Now;
            while (_aheadClock.Elapsed.TotalMilliseconds < CrowdAheadMs && _shaped.TryDequeue(out (int Template, Pending Pending) next))
            {
                if (next.Pending.Made || !_pending.TryGetValue(next.Template, out Pending waiting) || waiting != next.Pending) continue;
                MakeCrowdMeshes(next.Template, next.Pending, next.Pending.Geometry, next.Pending.Cards, ref t);
            }
        }

        /// <summary>A load that is watched (LoadSteps) has the time: the waiting heads begun on the workers now, beside the rest of it.</summary>
        public void BeginCrowd() { if (CrowdAhead && _pending.Count > 0 && _ahead == null) StartCrowdAhead(); }

        /// <summary>And made into meshes, some a step, before the first picture, which else made them all at once.</summary>
        public System.Collections.IEnumerator CrowdSteps()
        {
            if (_ahead == null) yield break;
            yield return _aheadWork;
            long since = LoadLap.Now, t = since;
            while (_shaped.TryDequeue(out (int Template, Pending Pending) next))
            {
                if (next.Pending.Made || !_pending.TryGetValue(next.Template, out Pending waiting) || waiting != next.Pending) continue;
                MakeCrowdMeshes(next.Template, next.Pending, next.Pending.Geometry, next.Pending.Cards, ref t);
                if (LoadLap.MsSince(since) > 20) { yield return "heads: some of the crowd's"; since = t = LoadLap.Now; }
            }
            yield return "heads: the crowd's";
        }

        private void StopCrowdAhead()
        {
            _ahead?.Cancel();
            _ahead = null;
            while (_shaped.TryDequeue(out _)) { }
        }
    }
}
