// Slice C7.1 part 3: armourCoverOf's cache on a man's kit (src/physics.js:1099-1121), held by the census' GearTraits (gen-shape fills the
// partial; only Core/Engine may declare its other parts).
namespace Hacs.Sim.Engine
{
    public sealed partial class GearTraits
    {
        /// <summary>armourCoverOf's cache (physics.js:1119 `Object.defineProperty(gear, 'coverCache', ...)`, not enumerable): not a key of any record.</summary>
        internal Physics.Arms.KitCover CoverCache;

        /// <summary>Whether CoverCache holds the answer (the source's `gear.coverCache !== undefined`; the answer itself may be null).</summary>
        internal bool CoverCached;

        /// <summary>What each place of the kit stops of a point (Arms.Built), read once from its build: not a key of any record, made again where it is missing.</summary>
        internal Physics.Arms.BuiltProof[] Proof;

        // The guard over each whole part (Arms.ProtectionAt with no place along it and no surface struck) and the kit's gaps (Gaps.GapsOf), read once from the
        // records of the kit they are read of, and again if those are others: a kit's records are not written once it is made. Nobody writes either answer.
        private object _wholeOf, _wholeUnder, _gapsOf;
        private Tables _wholeTables, _gapsTables;
        private System.Collections.Generic.List<string> _wholeKeys;
        private System.Collections.Generic.List<Physics.GuardOver> _wholeGuards;
        private Physics.GapsView _gapsRead;

        internal Physics.GuardOver WholeGuard(Tables t, string key)
        {
            if (_wholeKeys == null || _wholeOf != (object)Protection || _wholeUnder != (object)Under || _wholeTables != t) return null;
            for (int i = 0; i < _wholeKeys.Count; i++) if (Foundation.Js.SameText(_wholeKeys[i], key)) return _wholeGuards[i];
            return null;
        }

        internal Physics.GuardOver KeepWholeGuard(Tables t, string key, Physics.GuardOver guard)
        {
            if (_wholeKeys == null || _wholeOf != (object)Protection || _wholeUnder != (object)Under || _wholeTables != t)
            {
                _wholeKeys = new System.Collections.Generic.List<string>();
                _wholeGuards = new System.Collections.Generic.List<Physics.GuardOver>();
                _wholeOf = Protection;
                _wholeUnder = Under;
                _wholeTables = t;
            }
            _wholeKeys.Add(key);
            _wholeGuards.Add(guard);
            return guard;
        }

        internal Physics.GapsView GapsRead(Tables t) => _gapsRead != null && _gapsOf == (object)Gaps && _gapsTables == t ? _gapsRead : null;

        internal Physics.GapsView KeepGaps(Tables t, Physics.GapsView view)
        {
            _gapsOf = Gaps;
            _gapsTables = t;
            return _gapsRead = view;
        }

        /// <summary>How he sits a horse by his kit and people (Mounted.SeatFor), looked up once: not a key of any record, looked up again where it is missing.</summary>
        internal RiderSeat Seat;

        /// <summary>Whether Seat holds the answer (which may be null).</summary>
        internal bool SeatKnown;
    }
}
