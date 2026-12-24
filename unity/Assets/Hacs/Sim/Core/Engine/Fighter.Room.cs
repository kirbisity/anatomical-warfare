// The two rooms a man's intents are made in, in turn (Physics/PoseRoom.cs). Scratch, not state: private, so no snapshot, probe or copy of a man reads them.
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter
    {
        private PoseRoom _room, _roomBefore;

        /// <summary>The room his intent of now is made in.</summary>
        internal PoseRoom Room => _room ??= new PoseRoom();

        /// <summary>Its vectors (good until his next intent but one: PoseRoom).</summary>
        internal V3Pool Vec => Room.Vec;

        private double[] _knockA, _knockB;

        /// <summary>The array his decayed knock is written in (checkBalance, every step): one of two of his own, never the one he holds now.</summary>
        internal double[] NextKnock()
        {
            if (_knockA == null) { _knockA = new double[3]; _knockB = new double[3]; }
            return ReferenceEquals(Knock, _knockA) ? _knockB : _knockA;
        }

        /// <summary>The other room, emptied, for the intent now begun. <paramref name="poison"/>: what it held is made NaN, so a use after its time shows (V3Pool.Poison).</summary>
        internal PoseRoom NextRoom(bool poison)
        {
            PoseRoom next = _roomBefore ?? new PoseRoom();
            _roomBefore = _room;
            _room = next;
            next.Vec.Poison = poison;
            next.Begin();
            return next;
        }
    }
}
