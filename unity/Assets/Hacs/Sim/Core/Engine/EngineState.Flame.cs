// flame.js's module-level scratch (slice C7.5e). A get-only property, not a field: the probe list (probefields.mjs) and the codec see public
// fields only, and a scratch is never dumped (Lifetime.Scratch: written before it is read within one call).
namespace Hacs.Sim.Engine
{
    public sealed partial class EngineState
    {
        /// <summary>flame.js:392 `TORCH_FIRE`: a torch's fire, filled by torchFire and read within searClothes (nothing allocated a step).</summary>
        public Physics.TorchFirePoints TorchFire { get; } = new Physics.TorchFirePoints();
    }
}
