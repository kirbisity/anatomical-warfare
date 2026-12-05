// What aging.js and physiology.js read of a body's inputs (the object body.js's normaliseInputs makes and buildBody takes): sex, heightCm,
// age, exercise, calories, frame, and `build` (a fixed build: a robot, an animal). Declared here by slice C4a because the two modules need
// it first; C6a (body.js) adds the members of the rest of the inputs to this partial class, and keeps these.
// An absent number is null, never 0 or NaN (RULES.md): `inputs.age ?? 27` is `Js.Coalesce(Age, 27)`; where the source does arithmetic on an absent
// one (undefined is NaN there) the port reads it as NaN, so the results are the source's.

namespace Hacs.Sim.Body
{
    public sealed partial class BodyInputs
    {
        /// <summary>'male' | 'female' (anything else reads as male where the source falls back to `.male`, and as undefined, NaN, where it does not).</summary>
        public string Sex;

        /// <summary>`heightCm`; NaN where the source's is undefined.</summary>
        public double HeightCm = double.NaN;

        public double? Age;
        public double? Exercise;
        public double? Calories;

        /// <summary>`frame`: 'small' | 'medium' | 'large' (inputsForProfile writes it; the leaf modules read nothing from it).</summary>
        public string Frame;

        /// <summary>`inputs.build` is set (a truthy fixed build): never starving. Not a key of the source's (set where `build` is read or spread).</summary>
        [Engine.NotInSnapshot] public bool HasBuild;

        /// <summary>`{ ...inputs }`: a copy to change one member of.</summary>
        public BodyInputs Copy() => (BodyInputs)MemberwiseClone();
    }
}
