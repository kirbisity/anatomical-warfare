// Slice G10: a battle the C# simulation fights, written as the replay the viewer already plays (HRPL v12, unity/Tools~/replay.mjs's format).
// One path for any battle C# can start: a BattleStart (how world 0 is made, how the world steps, how it is judged) is fought from world 0,
// each frame encoded by the frame producer as the JS's recorder encodes it (Core/Game/Frames through Core/Game/Host LiveEncoder: hrpl.mjs
// createEncoder's header, frames and events), and at the end the file is put together as replay.mjs record() puts it: the header with the
// tables as they stand, every frame, then the trailer (EVENTS, the kinds, the strings, IMPACT: hrpl.mjs writeTrailer), one gzip stream.
// No UnityEngine here: unity/Tools~/battles (the dotnet runner) links this file, and the viewer's tests run it in the editor.
//
// The judge is the page's: battleend.js judgeBattle after every step (main.js and simworker.js judge after a tick, one step a tick at 60 Hz).
// A battle is fought to its verdict and on for `TailSeconds` (decided is not over: the winners chase, main.js:1503), or for a fixed number of
// steps with no verdict awaited (the replays' own length: replay.mjs fights them unjudged). A stop (a NotPortedException, any throw) ends the
// record at the last whole frame, and is the result's to report.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A battle C# can start: its record's names, how its world 0 is made, and its driver (one step of 1/60 s) and judge. The seams: a recorded
    /// createWorld call (`args`), C#'s own createSim (`createSim`: Game/FlagshipDuels), and a scenario level from the game's setup (`level`:
    /// B6a's, when it merges); each is a function that fills these in (unity/Tools~/battles BattleStarts).
    /// </summary>
    public sealed class BattleStart
    {
        /// <summary>The record's key (the viewer's picker label) and title.</summary>
        public string Key, Title;
        /// <summary>The place the viewer draws it in (createEncoder's `place`), or null: the world's own.</summary>
        public string Place;
        /// <summary>How world 0 is made (`args`, `createSim`, `level`), and the driver's name (`replay`: thinkAll then step; `sim`: sim.js stepSim, watched).</summary>
        public string Made, Driver;
        public Func<World> Make;
        /// <summary>One step of the fight (1/60 s), as its driver steps it.</summary>
        public Action<World> Step;
        /// <summary>battleend.js judgeBattle (the verdict now, or null while undecided); null: the fight is not judged (a replay's fixed length).</summary>
        public Func<World, Verdict> Judge;
    }

    /// <summary>How long a battle is fought and how it is recorded.</summary>
    public sealed class BattleRun
    {
        /// <summary>Source steps a frame (HRPL's stride: 1, every step).</summary>
        public int Stride = 1;
        /// <summary>Exactly this many steps, no verdict awaited (0: to the verdict).</summary>
        public int Steps;
        /// <summary>The most steps fought waiting for a verdict (54,000: 900 s; battleend.js battleTimeLimit is 300 s after first contact, never past 600 s with no contact, so 900 s at the latest at the default limits).</summary>
        public int MaxSteps = 54000;
        /// <summary>Seconds fought on after the verdict, so the record shows what follows it.</summary>
        public double TailSeconds = 3;
        /// <summary>Each step's hash after the step and the judge (sim.js worldHash), or null: none taken.</summary>
        public Func<World, string> Hash;
        /// <summary>Heard every <see cref="SayEvery"/> steps: the steps so far.</summary>
        public Action<int> Progress;
        public int SayEvery = 600;
        /// <summary>The wire version written (LiveEncoder's): v12 (<see cref="HrplHeaderRecords.Version"/>) unless set; <see cref="HrplRebuilt.Version"/> (v14) records the shots.</summary>
        public int Version = HrplHeaderRecords.Version;
    }

    /// <summary>What a battle's record holds and how its fight went.</summary>
    public sealed class BattleResult
    {
        public string Key, Title, Made, Driver;
        public int Men, Red, Blue, Riders;
        public int Steps, Frames, Stride, Events;
        public long RawBytes, FileBytes;
        /// <summary>The verdict (winner null: a draw), the step it was given at (0: none), and the fight's state at the record's end.</summary>
        public Verdict Verdict;
        public int VerdictStep;
        public bool Over;
        /// <summary>What stopped the fight before its end (null: nothing), at which step (1-based) and in which half.</summary>
        public Exception Stop;
        public int StopStep;
        public double WallMs, StepMs, EncodeMs;
        /// <summary>Each step's hash (<see cref="BattleRun.Hash"/>), step 1 first.</summary>
        public readonly List<string> Hashes = new List<string>();
    }

    public static class BattleRecorder
    {
        /// <summary>
        /// Fight <paramref name="start"/> from its world 0 as <paramref name="run"/> says and write its record, gzipped, to <paramref name="output"/>.
        /// The frames wait in <paramref name="frames"/> (a stream the caller owns: a temporary file for a long battle; null: memory) until the header,
        /// which holds the tables as they stand at the end, is written before them.
        /// </summary>
        public static BattleResult Record(Tables t, HrplFaceManifest faces, BattleStart start, BattleRun run, Stream output, Stream frames = null)
        {
            if (start.Make == null || start.Step == null) throw new ArgumentException("a battle start needs Make and Step");
            int stride = Math.Max(1, run.Stride);
            var clock = Stopwatch.StartNew();
            var result = new BattleResult { Key = start.Key, Title = start.Title, Made = start.Made, Driver = start.Driver, Stride = stride };
            World world = start.Make();
            foreach (Fighter fighter in world.Fighters) // js-for-of
            {
                result.Men++;
                if (fighter.Corner == "red") result.Red++;
                else if (fighter.Corner == "blue") result.Blue++;
            }
            foreach (int mount in HrplFrames.MountsAtStart(world)) if (mount >= 0) result.Riders++; // js-for-of
            var spec = new HrplSpec { Title = start.Title, Key = start.Key, Place = start.Place, Stride = stride };
            // (lane 5, round 2: the run's wire version: v12 by default (the replays the C#'s record is compared with byte for byte), HrplRebuilt.Version
            // (v14) for a record that carries the shots and their landings in EVENTS; the header and trailer follow it)
            var encoder = new LiveEncoder(t, world, spec, faces, run.Version);
            var events = new List<HrplEvent>();
            var impacts = new HrplWriter(1 << 12);
            var kept = new List<SimEvent>();
            var frame = new HrplWriter(1 << 16);
            Stream body = frames ?? new MemoryStream();
            long bodyStart = body.Position;
            var stepClock = new Stopwatch();
            var encodeClock = new Stopwatch();

            // frame 0: the world as made (what happened as it was made shown with it)
            encodeClock.Start();
            Encode(encoder, 0, frame, events, kept, impacts, body);
            encodeClock.Stop();
            int count = 1, steps = 0, tailSteps = (int)Math.Round(run.TailSeconds * HrplHeaderRecords.StepHz);
            while (true)
            {
                if (run.Steps > 0 ? steps >= run.Steps : result.VerdictStep > 0 ? steps >= result.VerdictStep + tailSteps : steps >= run.MaxSteps) break;
                try
                {
                    stepClock.Start();
                    for (int s = 0; s < stride; s++)
                    {
                        start.Step(world);
                        steps++;
                        if (start.Judge != null && result.VerdictStep == 0 && start.Judge(world) != null) result.VerdictStep = steps;
                        if (run.Hash != null) result.Hashes.Add(run.Hash(world));
                        if (run.Progress != null && steps % Math.Max(1, run.SayEvery) == 0) run.Progress(steps);
                    }
                    stepClock.Stop();
                }
                catch (Exception e)
                {
                    stepClock.Stop();
                    result.Stop = e;
                    result.StopStep = steps + 1;
                    break;
                }
                encodeClock.Start();
                bool whole = Encode(encoder, count, frame, events, kept, impacts, body);
                encodeClock.Stop();
                if (!whole)
                {
                    // (hrpl.mjs writeFrame: a delta past an i16 is a keyframe live, an error in a file, which keeps deltas after frame 0)
                    result.Stop = new InvalidOperationException("replay: frame " + count + ": a channel moved more than an i16 delta (32.767 m) in one frame; the file cannot hold it");
                    result.StopStep = steps;
                    break;
                }
                count++;
            }
            result.Steps = steps;
            result.Frames = count;
            result.Events = events.Count;
            result.Verdict = world.Verdict;
            result.Over = world.Over;

            // the file: the header (the tables as they stand), the frames, the trailer
            long frameBytes = body.Position - bodyStart;
            var head = new HrplWriter(1 << 16);
            encoder.WriteHeader(head, count);
            var tail = new HrplWriter(1 << 16);
            WriteTrailer(tail, encoder.Events, events, impacts);
            byte[] headBytes = head.Done(), tailBytes = tail.Done();
            result.RawBytes = headBytes.Length + frameBytes + tailBytes.Length;
            long outputStart = output.CanSeek ? output.Position : 0;
            using (var gzip = new GZipStream(output, CompressionLevel.Optimal, true))
            {
                gzip.Write(headBytes, 0, headBytes.Length);
                body.Position = bodyStart;
                var buffer = new byte[1 << 16];
                long left = frameBytes;
                while (left > 0)
                {
                    int read = body.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                    if (read <= 0) throw new IOException("the frames' stream ended early");
                    gzip.Write(buffer, 0, read);
                    left -= read;
                }
                gzip.Write(tailBytes, 0, tailBytes.Length);
            }
            if (frames == null) body.Dispose();
            result.FileBytes = output.CanSeek ? output.Position - outputStart : 0;
            result.StepMs = stepClock.Elapsed.TotalMilliseconds;
            result.EncodeMs = encodeClock.Elapsed.TotalMilliseconds;
            result.WallMs = clock.Elapsed.TotalMilliseconds;
            return result;
        }

        /// <summary>The record of <paramref name="start"/> as bytes (the gzip file), and its result.</summary>
        public static byte[] RecordBytes(Tables t, HrplFaceManifest faces, BattleStart start, BattleRun run, out BattleResult result)
        {
            using var output = new MemoryStream();
            result = Record(t, faces, start, run, output);
            return output.ToArray();
        }

        /// <summary>
        /// replay.mjs record()'s frame: the world's new kept events (collect), then the frame (writeFrame), appended to <paramref name="body"/>. False
        /// where a frame after the first came out absolute (a delta past an i16), which the file cannot hold.
        /// </summary>
        private static bool Encode(LiveEncoder encoder, int index, HrplWriter frame, List<HrplEvent> events, List<SimEvent> kept, HrplWriter impacts, Stream body)
        {
            kept.Clear();
            events.AddRange(encoder.Collect(index, kept));
            foreach (SimEvent e in kept) HrplEvents.WriteImpact(impacts, e); // js-for-of
            frame.Reset();
            bool absolute = encoder.WriteFrame(index, frame, false);
            byte[] bytes = frame.Done();
            body.Write(bytes, 0, bytes.Length);
            return index == 0 || !absolute;
        }

        /// <summary>hrpl.mjs writeTrailer: EVENTS (u32 count, each record), the kinds (u8 count, str each), the strings (u16 count, str each), IMPACT (one record an event).</summary>
        public static void WriteTrailer(HrplWriter out_, HrplEventState state, List<HrplEvent> events, HrplWriter impacts)
        {
            out_.U32(events.Count);
            foreach (HrplEvent e in events) HrplEvents.WriteEvent(out_, e); // js-for-of
            out_.U8(state.Kinds.Count);
            foreach (string kind in state.Kinds) out_.Str(kind); // js-for-of
            out_.U16(state.Texts.Count);
            foreach (string text in state.Texts) out_.Str(text); // js-for-of
            byte[] records = impacts.Done();
            out_.Bytes(records);
        }
    }
}
