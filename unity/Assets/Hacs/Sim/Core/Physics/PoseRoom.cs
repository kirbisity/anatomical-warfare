// The room a man's intent of one step is made in (allocation lane, Unity's own): the intent, its stance, its points and the pose's fifteen, all reused.
// Each man has two, taken in turn (Fighter.NextRoom, called once at the head of updateIntent): while the new intent is made in one, the last one, still
// read (his desired pose, his bank), lies untouched in the other. So whatever comes from a room is good until his next intent but one is begun, and
// nothing that must outlive that (a blow's aim, a couched line, what his guard read) may be kept from it: those are arrays of their own.
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    public sealed class PoseRoom
    {
        /// <summary>The points and directions of this intent, and its making's temporaries.</summary>
        public readonly V3Pool Vec = new V3Pool();
        internal readonly Intent Intent = new Intent();
        /// <summary>An intent of a stance alone (`{ stance }`), for the guard a pose is measured from.</summary>
        internal readonly Intent StanceOnly = new Intent();
        internal readonly List<double[]> Desired = new List<double[]>(P.Count);
        internal readonly List<double[]> Guard = new List<double[]>(P.Count);
        internal readonly LifeFns.Idle Idle = new LifeFns.Idle();
        internal readonly Sided<double[]> GuardOffset = new Sided<double[]>();
        internal readonly IntentFns.PoseIntentOf Posed = new IntentFns.PoseIntentOf(null);
        /// <summary>
        /// A hand asked to hang at his side this step (the point asked, and how much of it is that: 1 all): its height is told from his hips
        /// once the step's whole intent is known (IntentFns.HandsAtHisSide), not from the ground.
        /// </summary>
        internal double[] SideL, SideR;
        internal double SideShareL, SideShareR;
        internal void AtSide(string side, double[] point, double share) { if (side == "l") { SideL = point; SideShareL = share; } else { SideR = point; SideShareR = share; } }
        internal bool IsAtSide(string side, double[] point) => point != null && ReferenceEquals(side == "l" ? SideL : SideR, point);
        private readonly List<string> _arms = new List<string>(2), _bothArms = new List<string>(3);
        private readonly List<Stance> _stances = new List<Stance>();
        private int _stanceCount;

        internal void Begin()
        {
            Vec.Release(0);
            Intent.Blank();
            SideL = SideR = null;
            SideShareL = SideShareR = 0;
            StanceOnly.Stance = null;
            _stanceCount = 0;
        }

        /// <summary>`{ ...from }` (Stance.Copy) in a stance of the room's.</summary>
        internal Stance Copy(Stance from)
        {
            if (_stanceCount == _stances.Count) _stances.Add(new Stance());
            Stance into = _stances[_stanceCount++];
            from.CopyInto(into);
            return into;
        }

        /// <summary>`[main]` or `[main, off]` (<paramref name="off"/> null: none).</summary>
        internal List<string> Arms(string main, string off)
        {
            _arms.Clear();
            _arms.Add(main);
            if (off != null) _arms.Add(off);
            return _arms;
        }

        /// <summary>`[...arms, more]`.</summary>
        internal List<string> ArmsAnd(List<string> arms, string more)
        {
            _bothArms.Clear();
            for (int i = 0; i < arms.Count; i++) _bothArms.Add(arms[i]);
            _bothArms.Add(more);
            return _bothArms;
        }
    }
}
