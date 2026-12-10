// The run-time's first pass over a live bout, paid before it (slice B4b). A runtime that compiles a method on its first call (Mono's JIT, in the
// built player) pays for the sim's think and step, its frame records and its packets inside the first tick that steps: 97-118 ms there, which the
// tick's budget (SIM_WORKER.budgetMs) cut, so the fight's first frames dropped time. A warm-up fights a throwaway bout first: a LiveHost of its
// own over the same data, given the real bout's start, ticked a few steps and stopped. It is never shown and never recorded: its packets go
// nowhere, and its clock never moves (clock-free), so nothing of it hangs on the machine.
//
// It shares nothing with the bout after it but LiveHostData (the tables, the AI's and control's data, the faces' manifest), which a bout reads
// and never writes: one LiveHostData serves every session and two hosts at once in Tests/LiveHostTests.cs, and the sim holds no mutable static
// (EngineArchitectureTests). The proof is the bout's own: after a warm-up every answer is the sidecar's and the recording is the one made with
// none (Tests/LiveHostTests.cs AWarmUpLeavesTheBoutAfterItAsItWas; the viewer's CSharpSimTests on the worker).
using System;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Sim.Engine;

namespace Hacs.Game.Host
{
    /// <summary>What a warm-up did (none of it sent anywhere): the throwaway bout's steps and ticks, the packets it made, its first error.</summary>
    public sealed class LiveWarmUp
    {
        public int Steps, Ticks, Packets;
        /// <summary>The caller stopped it before its steps (its <c>go</c> said no).</summary>
        public bool Stopped;
        /// <summary>The first error packet's text (a start the source refuses), null with none.</summary>
        public string Error;
    }

    public sealed partial class LiveHost
    {
        /// <summary>A warm-up's steps by default: two seconds of the fight, twenty ticks of SIM_WORKER.mostSteps (the opening's think and step, its frames and packets).</summary>
        public const int WarmUpSteps = 120;

        /// <summary>
        /// A throwaway bout fought and dropped (slice B4b, above): a LiveHost of its own over <paramref name="data"/>, clock-free, its packets
        /// counted and dropped, given <paramref name="start"/> (the real bout's start packet), then ticks of SIM_WORKER.mostSteps steps each until it
        /// has taken <paramref name="steps"/> steps, then a stop. <paramref name="go"/> is asked before each tick (null: always); false ends it there.
        /// A NotPortedException of the start is the caller's (the real start would throw it too).
        /// </summary>
        public static LiveWarmUp WarmUp(LiveHostData data, byte[] start, int length, int steps, Func<bool> go = null)
        {
            var made = new LiveWarmUp();
            var host = new LiveHost(data, () => 0, (kind, payload, n) =>
            {
                made.Packets += 1;
                if (kind == LivePackets.Error && made.Error == null) made.Error = Encoding.UTF8.GetString(payload, 0, n);
            });
            host.Receive(LivePackets.Start, start, length);
            var tick = new HrplWriter(128);
            double dt = HostSpec.MostSteps * SimStep.Step;
            // (each tick carries a camera's view, as the page's keys form does every frame of a played bout: it engages the pad, whose command a
            // man played needs, sim.js:287 reads command.stick; no keys are pressed. With nobody played the pad makes no command of it.)
            byte[] view = Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}");
            // (a tick is due at least five steps; the count of ticks bounds the loop if one were not)
            while (host._bout != null && made.Steps < steps && made.Ticks <= steps)
            {
                if (go != null && !go())
                {
                    made.Stopped = true;
                    break;
                }
                tick.Reset();
                tick.F64(dt);
                tick.F64(1);
                tick.F64(made.Ticks * dt);
                tick.U8(0);
                tick.Bytes(view);
                byte[] payload = tick.Done();
                host.Receive(LivePackets.Tick, payload, payload.Length);
                made.Ticks += 1;
                if (host._bout != null) made.Steps = host._bout.Host.Steps;
            }
            if (host._bout != null) host.Receive(LivePackets.Stop, Array.Empty<byte>(), 0);
            return made;
        }
    }
}
