// Slice P-SOUND: the men's part of a live sound packet as typed arrays. The in-process live path (CSharpSim: the host on a worker, the viewer's
// audio on the main thread) hands this across instead of the packet's "fighters" JSON text, which cost number-to-text on the host and a parse in
// the viewer (about 10 numbers a man, 510 men, every step). The JSON packet (HrplCues.SoundPacket) stays for replays, fixtures, key logs, tests and
// the twin; HrplCues.Fill writes what AudioFighter writes, as the viewer's AudioJson.Parse reads it back (a number that is not finite is null in the
// text: fear and adrenaline then read NaN (absent), exertion 0, a head or pelvis coordinate 0), so both paths carry the same values.
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Hacs.Game.Frames
{
    /// <summary>
    /// One packet's men: id, state, flags, fear, adrenaline, exertion, head and pelvis (x, y, z; NaN with no points), for <see cref="Count"/> men.
    /// Reused: the host rents one per tick from a pool, the viewer's audio gives it back (<see cref="Release"/>) once read. The arrays only grow.
    /// </summary>
    public sealed class SoundFrame
    {
        public const byte DormantBit = 1, CrawlingBit = 2, PanickedBit = 4;

        public int Count;
        public int[] Id = new int[0];
        public string[] State = new string[0];
        public byte[] Flags = new byte[0];
        public double[] Fear = new double[0], Adrenaline = new double[0], Exertion = new double[0];
        /// <summary>Head then pelvis, three numbers a man: [i * 3 ..+2].</summary>
        public double[] Head = new double[0], Pelvis = new double[0];

        /// <summary>Set by the renter: it reads the tick's sound events and the winner from here too, and the packet is then sent empty (all but a bout's first).</summary>
        public bool TakesEvents;
        /// <summary>Whether <see cref="Events"/> and <see cref="Winner"/> are this packet's (false: they are in its JSON).</summary>
        public bool HasEvents;
        public readonly List<CueEvent> Events = new List<CueEvent>();
        public string Winner;
        /// <summary>The fight's clock at this packet (its JSON's "time").</summary>
        public double Time;
        private readonly List<CueEvent> _made = new List<CueEvent>();

        /// <summary>The events copied into this frame's own (the feed's are written over by the next tick); null: a slot of the ring with none.</summary>
        internal void Hold(List<CueEvent> events, string winner)
        {
            Winner = winner;
            Events.Clear();
            for (int i = 0; i < events.Count; i++)
            {
                if (i == _made.Count) _made.Add(new CueEvent());
                CueEvent from = events[i];
                if (from == null) { Events.Add(null); continue; }
                CueEvent into = _made[i].Emptied();
                into.Keys.AddRange(from.Keys);
                into.Values.AddRange(from.Values);
                Events.Add(into);
            }
        }

        /// <summary>The pool this frame is given back to (null: none).</summary>
        public ConcurrentBag<SoundFrame> Home;

        /// <summary>Make room for `count` men and set <see cref="Count"/>.</summary>
        public void Begin(int count)
        {
            if (Id.Length < count)
            {
                int room = count + count / 4;
                Id = new int[room];
                State = new string[room];
                Flags = new byte[room];
                Fear = new double[room];
                Adrenaline = new double[room];
                Exertion = new double[room];
                Head = new double[room * 3];
                Pelvis = new double[room * 3];
            }
            Count = count;
        }

        /// <summary>Give the frame back to its pool, if it has one.</summary>
        public void Release() => Home?.Add(this);
    }
}
