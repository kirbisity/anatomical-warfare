// Interface stub (unity/ENGINE-DESIGN.md section 3.2). Namespace `Hacs.Sim`, as body.js is a top-level module (CORE-SEAMS:
// namespaces mirror source folders); C6a moves this file beside Body and adds `V3` and `Yaw` (pose.js:114-159) there too.

namespace Hacs.Sim
{
    /// <summary>
    /// The 15 particles (body.js:10-14 PARTICLES, P): a leaf of its own, so that pose and joints need not import body.
    /// Written here to make the stubs compile; in the port the indices are generated from body.js (numbers are never hand-typed).
    /// </summary>
    public static class P
    {
        public const int Head = 0, Neck = 1, LShoulder = 2, RShoulder = 3, LElbow = 4, RElbow = 5, LHand = 6, RHand = 7,
            Pelvis = 8, LHip = 9, RHip = 10, LKnee = 11, RKnee = 12, LFoot = 13, RFoot = 14, Count = 15;
    }
}
