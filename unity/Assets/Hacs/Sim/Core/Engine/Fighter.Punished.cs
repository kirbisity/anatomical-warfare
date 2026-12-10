// B10b: what `fighter.aiPunished` holds (ai.js:5190-5192): the blow or the jump of his man, kept by identity (`fighter.aiPunished !== opened`,
// then `= opened`; never read through). The census holds the place by identity (probe/census.mjs IDENTITY_PLACES) and the source stores either
// kind there, so the field is typed as the face of both (shape-overrides PLACE_TYPES, as IBreed is the face of a horse's and a robot dog's row).
namespace Hacs.Sim.Engine
{
    /// <summary>What `fighter.aiPunished` can hold: a Punch (a whiff, or a blow his man is committed to) or a JumpState (his man in the air over a body).</summary>
    public interface IPunished
    {
    }

    public sealed partial class Punch : IPunished
    {
    }

    public sealed partial class JumpState : IPunished
    {
    }
}
