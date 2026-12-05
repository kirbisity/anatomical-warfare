// The fighter's and world's fields of src/physics/press.js (slice C3a), in the source's names.
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter
    {
        /// <summary>`fighter.press`: the man's press record (pressRecord); null until he is in a press or drives.</summary>
        public PressRecord Press;
        /// <summary>`fighter.groundSlope` [sx, sz]: the floor's rise per metre along x and z; null off terrain (`undefined`).</summary>
        public double[] GroundSlope;
        /// <summary>`fighter.mount`: the horse he rides; null if none. Typed (Horse) when mounted.js is ported; press.js only tests it for presence.</summary>
        public object Mount;
        /// <summary>`fighter.crawling`.</summary>
        public bool Crawling;
        /// <summary>`fighter.air`: off the ground (a man's is a boolean).</summary>
        public bool Air;
        /// <summary>`fighter.dormant`.</summary>
        public bool Dormant;
    }

    public sealed partial class BodyModel
    {
        /// <summary>`body.massKg` (body.js buildBody): his mass. Declared by C3a for press.js; C6a's generated BodyModel replaces it.</summary>
        public double MassKg;
    }

    public sealed partial class World
    {
        /// <summary>`world.press`: the step's contacts, kept on the world and filled by recordContact; null until the first (`world.press ??= ...`).</summary>
        public PressContacts Press;
    }

    /// <summary>A fresh press record (one per fighter, reused): `{ load, count, others, nx, nz, fx, fz, tx, tz, dx, dz, knock }`.</summary>
    public sealed class PressRecord
    {
        public double Load;
        public int Count;
        public List<Fighter> Others = new List<Fighter>();
        public List<double> Nx = new List<double>();
        public List<double> Nz = new List<double>();
        public double Fx, Fz, Tx, Tz, Dx, Dz, Knock;
    }

    /// <summary>One pair in contact this step: `{ a, b, nx, nz, depth }`, stored from the lower id to the higher.</summary>
    public sealed class PressContact
    {
        public Fighter A, B;
        public double Nx, Nz, Depth;
    }

    /// <summary>`world.press`: `{ pairs: Map, list: [] }`.</summary>
    public sealed class PressContacts
    {
        public readonly OrderedMap<double, PressContact> Pairs = new OrderedMap<double, PressContact>();
        public readonly List<PressContact> List = new List<PressContact>();
    }
}
