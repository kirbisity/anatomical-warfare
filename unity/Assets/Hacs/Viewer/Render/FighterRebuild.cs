using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>(HRPL v14 REBUILT) The one place the drawing reads a man's rebuild serial: 0 until he is remade mid-bout (armour put on, the knight swapped in, a bow handed over), bumped each time.</summary>
    public static class RebuildSeam
    {
        /// <summary>Man <paramref name="fighter"/>'s rebuild serial: the hub's <see cref="IFrameSource.RebuiltSerial"/> (0 for a recorded file).</summary>
        public static int SerialOf(IFrameSource source, int fighter) => source.RebuiltSerial(fighter);
    }

    /// <summary>Compares each man's rebuild serial with the one last seen; a new source starts from its own serials (no rebuild at open).</summary>
    public sealed class RebuildWatch
    {
        private IFrameSource _source;
        private int[] _seen = Array.Empty<int>();

        public void Reset(IFrameSource source)
        {
            _source = source;
            _seen = new int[source?.FighterCount ?? 0];
            for (int i = 0; i < _seen.Length; i++) _seen[i] = RebuildSeam.SerialOf(source, i);
        }

        /// <summary>The men whose serial changed since the last call, into <paramref name="into"/> (cleared first). True when there was any.</summary>
        public bool Changed(IFrameSource source, List<int> into)
        {
            into.Clear();
            if (!ReferenceEquals(source, _source) || source.FighterCount != _seen.Length) { Reset(source); return false; }
            for (int i = 0; i < _seen.Length; i++)
            {
                int serial = RebuildSeam.SerialOf(source, i);
                if (serial == _seen[i]) continue;
                _seen[i] = serial;
                into.Add(i);
            }
            return into.Count > 0;
        }
    }

    /// <summary>
    /// Remakes a man's drawn model when his record changes mid-bout, through the same path that first built him: the skins (body and armour), the head,
    /// the hands and feet (kit), the machines' shells, the horse's look and tack, and the helmets' binding. The figures (weapons and the arms' drawing state) are not rebuilt:
    /// they read the latest record each frame, and their arms' state carries across, as the hub asks. A remake never adds or removes a horse.
    /// <para>First pass: the renderers build per fight, so a remake rebuilds the fight's set (a few milliseconds a remake, and remakes are rare). A per-man
    /// rebuild inside each renderer is the refinement.</para>
    /// </summary>
    public sealed class FighterRebuilder
    {
        private readonly BodyRenderer _bodies;
        private readonly HeadRenderer _heads;
        private readonly HandsFeetRenderer _handsFeet;
        private readonly HorseRenderer _horses;
        private readonly HelmetDresser _helmets;
        private readonly MachineRenderer _machines;
        private readonly RebuildWatch _watch = new RebuildWatch();
        private readonly List<int> _changed = new List<int>();

        /// <summary>How many remakes were drawn (for tests and the stats), and the last man remade (-1 none).</summary>
        public int Rebuilds { get; private set; }
        public int LastRebuilt { get; private set; } = -1;

        /// <summary>Called after a man is remade (his index): a test's or a view's hook.</summary>
        public event Action<int> Rebuilt;

        /// <param name="bodies">Any renderer may be null (a view without it).</param>
        public FighterRebuilder(BodyRenderer bodies, HeadRenderer heads, HandsFeetRenderer handsFeet, HorseRenderer horses, HelmetDresser helmets, MachineRenderer machines = null)
        {
            _machines = machines;
            _bodies = bodies;
            _heads = heads;
            _handsFeet = handsFeet;
            _horses = horses;
            _helmets = helmets;
        }

        /// <summary>A source opened: its serials are the ones its models were built from.</summary>
        public void Opened(IFrameSource source) { using (LoadLap.Time("rebuilder")) _watch.Reset(source); }

        /// <summary>Once a frame: remake the men whose serial changed (all of them in one build). True when any was.</summary>
        public bool Watch(IFrameSource source)
        {
            if (source == null || !_watch.Changed(source, _changed)) return false;
            Build(source);
            foreach (int i in _changed) Done(i);
            return true;
        }

        /// <summary>Remake man <paramref name="fighter"/> from the source's latest record (<see cref="IFrameSource.Fighter"/>).</summary>
        public void RebuildFighter(IFrameSource source, int fighter)
        {
            if (source == null || fighter < 0 || fighter >= source.FighterCount) return;
            Build(source);
            Done(fighter);
        }

        private void Build(IFrameSource source)
        {
            if (_bodies != null)
            {
                _bodies.Build(source);
                _heads?.Build(source, _bodies);
                _handsFeet?.Build(source, _bodies);
                _machines?.Build(source, _bodies);
            }
            _horses?.Build(source);
            _helmets?.Forget();
        }

        private void Done(int fighter)
        {
            Rebuilds++;
            LastRebuilt = fighter;
            Rebuilt?.Invoke(fighter);
        }
    }
}
