// Interface stub (unity/ENGINE-DESIGN.md section 3). Source: src/physics.js createFighter :158-296.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>
    /// One man. Partial, as World: the solver's fields are here; each mechanism's fields (the ~330 names createFighter declares
    /// at :193-285, and those added elsewhere) go in the partial file of the module that owns them, in the source's order.
    /// Reference type with identity: `fighter.seenPunch` is the other man's `punch`, events hold ids, not men.
    /// </summary>
    public sealed partial class Fighter
    {
        public int Id;
        public string Corner;
        public BodyModel Body;

        // ---- particles (physics.js:164): 15 x 3 float64, per man, as the source. See design 1.1 for why not one slab yet. ----
        [F64] public double[] X;
        [F64] public double[] V;
        [F64] public double[] Prev;
        public double[] InvMass;              // :165, a plain array of 15
        public double[] Radius;               // :166
        public List<Constraint> Constraints = new List<Constraint>();   // :167, filled :290-291

        // ---- root and pose (physics.js:168-169) ----
        public double[] Root;                 // [x, z]
        public double[] RootVelocity;         // [x, z]
        public double Yaw;
        public double Move;
        public double[][] Desired;            // the pose in his own frame, 15 points
        public double[][] Targets;            // the motors' aims in the world, written by integrate :6718
        [F64] public double[] HitAt;          // :171, 15, -1e9 = never

        // ---- state (physics.js:173-174) ----
        public string State = FighterStates.Up;
        public double MotorScale = 1;
        public double Stun, Stagger, StaggerFor, Dazed, DazedFor, DownTimer;
        public double Stamina = 1;
        public double[] Knock;                // :187

        // ---- the step's own (physics.js:196, set by chooseDetail :5906 and the substeps) ----
        /// <summary>'full' | 'coarse' | 'unseen' | 'proxy', or null before the first step (FighterDetails).</summary>
        public string Detail;
        public int? UnposedAt;                // :5975
        /// <summary>physics.js:5976 `Float32Array.from(fighter.v)`: float32 on purpose (a sim input). Null when not held.</summary>
        [F32] public float[] PoseVelocityF32;
        public int? PoseOverlapAt;
        public double? LimitStep;             // :6935
        public List<JointAtLimit> AtLimits;   // :6884 `fighter.atLimits ??= []`
        public double? PoseOwed;              // :5100
        public Arena Arena;                   // :2432, the world's, by reference

        // ---- drawn only, kept because the snapshot carries them (physics.js:5201-5204) ----
        [F32] public float[] ProxyFromF32;    // `proxyFrom ??= new Float32Array(...)`: null until his first pose beat
        public double[][] ProxyDirs;
        public int? ProxyAt;
        public int? ProxyEvery;
    }

    /// <summary>A distance constraint (physics.js:2284 `{ i, j, rest, compliance }`). A class while the port mirrors the source's objects.</summary>
    public sealed class Constraint
    {
        public int I;
        public int J;
        public double Rest;
        public double Compliance;
    }

    /// <summary>A limit a limp or rising body met this substep (physics.js:6884), stopped by stopAtLimits :6899.</summary>
    public sealed class JointAtLimit
    {
        public int Index;
        public int[] Others;
        public double[] Normal;
    }

    /// <summary>buildBody's result (body.js:1117). Fields come with C6a (types) and C6b (the function).</summary>
    public sealed partial class BodyModel
    {
        public double[] Masses;
        public double[] MotorForce;
        public double[] StrikeForce;
        public double[] TopSpeed;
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

    /// <summary>The 15 particles (body.js:10-14 PARTICLES, P), a leaf of its own so that pose and joints need not import body.</summary>
    public static class P
    {
        public const int Head = 0, Neck = 1, LShoulder = 2, RShoulder = 3, LElbow = 4, RElbow = 5, LHand = 6, RHand = 7,
            Pelvis = 8, LHip = 9, RHip = 10, LKnee = 11, RKnee = 12, LFoot = 13, RFoot = 14, Count = 15;
    }
}
