// B10b: a man cut through the trunk and his two parts (physics.js:10069 trunkHalf, :10101 stepHalves). A part is `Object.create(defender)`: a body of
// its own arrays (x, v, prev, invMass, radius, constraints, limp, atLimits, strain) that reads the rest of him. In C# it is a Fighter copied from
// him (AsHalf), with the arrays replaced, and the five numbers the JS puts on it (`real`, `rebuild`, `upper`) in a HalfPart. The snapshot cannot
// write such a man (simsnapshot.js throws on one), so no JS record holds one and nothing here is a key of the source's fighter.
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    /// <summary>What trunkHalf puts on a part: `real` (the particles that are his in it), `upper`, and `rebuild` ({ stub, anchor, scale, moved }: halfPoints).</summary>
    public sealed class HalfPart
    {
        public bool Upper;
        public int[] Real;
        public int Stub;
        public int Anchor;
        public double Scale;
        public int[] Moved;
    }

    public sealed partial class Fighter
    {
        /// <summary>The part of a man cut in two that this Fighter is (null for a man).</summary>
        [NotInSnapshot] public HalfPart Part;

        /// <summary>
        /// `Object.create(this)`: a Fighter that is this man as he is now, with his own key log (a write to the part is not a write to him).
        /// The caller gives it its own arrays.
        /// </summary>
        public Fighter AsHalf()
        {
            var half = (Fighter)MemberwiseClone();
            ((IJsKeyLogged)half).KeyLog = ((IJsKeyLogged)this).KeyLog?.Copy();
            half.Part = null;
            return half;
        }
    }
}
