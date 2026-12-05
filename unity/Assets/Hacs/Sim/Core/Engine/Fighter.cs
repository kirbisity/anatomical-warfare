// unity/ENGINE-DESIGN.md section 3. Source: src/physics.js createFighter :158-296.

namespace Hacs.Sim.Engine
{
    /// <summary>
    /// One man. Partial, as World: the source's keys (createFighter's literal :162-286 first, in its order, then those added
    /// elsewhere) are declared in Fighter.Fields.g.cs, generated from the field census (design 5.1); a mechanism's C#-only members
    /// go in a file of their own. Reference type with identity: `fighter.seenPunch` is the other man's `punch`. Every sub-object
    /// and every spec is a class compared by reference, never a record or a type with value equality (polegrip.js:34 and the
    /// memos compare specs by identity).
    /// </summary>
    public sealed partial class Fighter
    {
    }

    /// <summary>A distance constraint (physics.js:2284 `{ i, j, rest, compliance }`). Fields: Fighter.Fields.g.cs.</summary>
    public sealed partial class Constraint
    {
    }

    /// <summary>A limit a limp or rising body met this substep (physics.js:6884), stopped by stopAtLimits :6899. Fields: Fighter.Fields.g.cs.</summary>
    public sealed partial class JointAtLimit
    {
    }

    /// <summary>buildBody's result (body.js:1117). Fields: Fighter.Fields.g.cs; C6 builds it.</summary>
    public sealed partial class BodyModel
    {
    }

    /// <summary>`fighter.state` (physics.js:173, :5369, :6461-6572, :11887). Strings, as the source and the snapshot have them.</summary>
    public static class FighterStates
    {
        public const string Up = "up";
        public const string Down = "down";
        public const string Out = "out";
        public const string Rising = "rising";
    }

    /// <summary>`fighter.detail` (physics.js:5258, :5912-5956).</summary>
    public static class FighterDetails
    {
        public const string Full = "full";
        public const string Coarse = "coarse";
        public const string Unseen = "unseen";
        public const string Proxy = "proxy";
    }
}
