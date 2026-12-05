// TEMPORARY: replaced by E0's BodyModel.Fields.g.cs (generated from the census of body.js:1117's literal); delete this file at that merge.
// The fields the code compiled before E0 reads: the stub's four arrays, and `inputs` (joints.js:173 shoulderRangeOf reads body.inputs.build.shoulder).
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class BodyModel
    {
        public BodyInputs Inputs;
        public double[] Masses;
        public double[] MotorForce;
        public double[] StrikeForce;
        public double[] TopSpeed;
    }
}
