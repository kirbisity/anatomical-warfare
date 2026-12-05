// The types of src/horses.js's functions (slice C4d). The tables' classes are generated (HorsesTables.g.cs: HorseBreed, HorseLoad, BardingKit, BardingPart;
// RobotDogsTables.g.cs: RobotDog, DogShape ...); what is here is what a function takes and gives that is no table object.
//
// STATE: a horse's `spec` is breedOf's result, the table's own object: a HorseBreed (HORSES) or a RobotDog (ROBOT_DOGS), two JS tables of one kind of
// object ("a breed"), so two generated classes behind one read-only face, IBreed. The state's `finish` is mountOf's own object: the census' Engine.Finish.
// Never stored: MountKit (mountOf's `{ breed, barding, finish }`, read by createHorse, which copies the keys), MountedTeams (mountedTeams' result),
// BardingFacing (bardingAt's argument).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>
    /// What every breed has, a HORSES row and a ROBOT_DOGS row alike (the eleven keys of HORSES' rows, which dogTurning's spread keeps in a dog's):
    /// `breedOf(key)`'s result. A dog's own keys (shape, gaits, harm ...) are on <see cref="RobotDog"/>: a caller that reads them casts, as JS reads
    /// `breed.shape ?? HORSE_SHAPE` (a HorseBreed has none).
    /// </summary>
    public interface IBreed
    {
        string Label { get; }
        double Mass { get; }
        double Withers { get; }
        double Gallop { get; }
        double Canter { get; }
        double Trot { get; }
        double Walk { get; }
        double Accel { get; }
        double Lateral { get; }
        double Spin { get; }
        string[] Coats { get; }
    }

    public sealed partial class HorseBreed : IBreed
    {
        string IBreed.Label => Label;
        double IBreed.Mass => Mass;
        double IBreed.Withers => Withers;
        double IBreed.Gallop => Gallop;
        double IBreed.Canter => Canter;
        double IBreed.Trot => Trot;
        double IBreed.Walk => Walk;
        double IBreed.Accel => Accel;
        double IBreed.Lateral => Lateral;
        double IBreed.Spin => Spin;
        string[] IBreed.Coats => Coats;
    }

    public sealed partial class RobotDog : IBreed
    {
        string IBreed.Label => Label;
        double IBreed.Mass => Mass;
        double IBreed.Withers => Withers;
        double IBreed.Gallop => Gallop;
        double IBreed.Canter => Canter;
        double IBreed.Trot => Trot;
        double IBreed.Walk => Walk;
        double IBreed.Accel => Accel;
        double IBreed.Lateral => Lateral;
        double IBreed.Spin => Spin;
        string[] IBreed.Coats => Coats;
    }

    /// <summary>
    /// What horses.js reads of a man's inputs (body.js normaliseInputs' object, or a builder's or a setup file's entry): what outfits.js reads
    /// (IOutfitInputs: `outfit`, `faction` ...) and `mounted`, which mountAll and mountedTeams write.
    /// </summary>
    // SEAM (C6b.3): body.js's inputs (BodyInputs) implement this, with IOutfitInputs and ILoadoutInputs.
    public interface IHorseInputs : IOutfitInputs
    {
        /// <summary>`inputs.mounted` as it is (JsValue.Undefined for a key it lacks): read for truth, and for `=== undefined`; set by mountAll and mountedTeams (a key written, a new one last).</summary>
        JsValue Mounted { get; set; }

        /// <summary>`{ ...inputs }`: a new inputs with the same keys (mountedTeams' copies).</summary>
        IHorseInputs Spread();
    }

    /// <summary>
    /// What mountedTeams reads of a setup file: its side-level `mounted` and `mountedSides`, the same two under `teams`, and each side's list of
    /// entries (`file.teams[corner]`, null where `file.teams` or the list is undefined: JS throws a TypeError there).
    /// </summary>
    public interface IMountedFile
    {
        JsValue Mounted { get; }
        JsValue MountedSides { get; }
        JsValue TeamsMounted { get; }
        JsValue TeamsMountedSides { get; }
        IReadOnlyList<IHorseInputs> Team(string corner);
    }

    /// <summary>mountOf's `{ breed, barding, finish }`: the breed's key, the barding's key ('bare' for none) and the bard's finish (the state's own class).</summary>
    public sealed class MountKit
    {
        public readonly string Breed;
        public readonly string Barding;
        public readonly Finish Finish;

        public MountKit(string breed, string barding, Finish finish)
        {
            Breed = breed;
            Barding = barding;
            Finish = finish;
        }
    }

    /// <summary>mountedTeams' `{ red: [inputs...], blue: [inputs...] }`: copies, the file's entries untouched.</summary>
    public sealed class MountedTeams
    {
        public readonly List<IHorseInputs> Red;
        public readonly List<IHorseInputs> Blue;

        public MountedTeams(List<IHorseInputs> red, List<IHorseInputs> blue)
        {
            Red = red;
            Blue = blue;
        }
    }

    /// <summary>bardingAt's `facing`: `{ normal, yaw }`, the struck surface's outward normal and the horse's heading.</summary>
    public sealed class BardingFacing
    {
        public readonly double[] Normal;
        public readonly double Yaw;

        public BardingFacing(double[] normal, double yaw)
        {
            Normal = normal;
            Yaw = yaw;
        }
    }
}
