// The tables of the two mount modules (slice C4d): robotdogs.js and horses.js, generated (unity/Tools~/gen-robotdogs.mjs, gen-horses.mjs).
// Tables.cs's Load builds them (robotdogs.js first: horses.js imports it), its constructor and With carry them.
namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>robotdogs.js: ROBOT_DOGS, DOG_JUMP, ROBOT_SHELL.</summary>
        public readonly RobotDogsTables RobotDogs;

        /// <summary>horses.js: HORSES, HORSE_LOAD, BARDING.</summary>
        public readonly HorsesTables Horses;
    }
}
