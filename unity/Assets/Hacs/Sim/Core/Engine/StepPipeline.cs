// Interface stub (unity/ENGINE-DESIGN.md section 2). The step as an explicit, ordered list of phases.
// Source: src/physics.js step :5073, stepWorld :5078-5239.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>One world-level call or loop of stepWorld, whole: a loop's body is never split across phases (design 2.2).</summary>
    public interface IStepPhase
    {
        /// <summary>The phase's name: its key in the order test and in the phase probes.</summary>
        string Name { get; }
        void Run(World world, double dt);
    }

    /// <summary>One world-level call or loop inside the substep loop (physics.js:5124-5194).</summary>
    public interface ISubstepPhase
    {
        string Name { get; }
        void Run(World world, in Substep substep);
    }

    /// <summary>The substep loop's locals (physics.js:5124-5125).</summary>
    public readonly struct Substep
    {
        /// <summary>`substep`, 0 .. WORLD.substeps - 1.</summary>
        public readonly int Index;
        /// <summary>`h` = dt / WORLD.substeps (:5120).</summary>
        public readonly double H;
        /// <summary>`time` = world.time + substep * h (:5125).</summary>
        public readonly double Time;

        public Substep(int index, double h, double time)
        {
            Index = index;
            H = h;
            Time = time;
        }
    }

    /// <summary>Called between phases by a parity run (design 4.4); null in a fight.</summary>
    public interface IPhaseProbe
    {
        void Before(World world, string phase, int substep);
        void After(World world, string phase, int substep);
    }

    /// <summary>
    /// The ordered phases of one outer step. Immutable: `InsertAfter` and friends return a new pipeline, so a world's
    /// order cannot change under it, and two worlds may run different mechanics.
    /// </summary>
    public sealed class StepPipeline
    {
        /// <summary>The source's order, exactly (design 2.1): the names of StepPhases in sequence, the substep phases inside StepPhases.Substeps.</summary>
        public static StepPipeline Source() => throw new System.NotImplementedException();

        public IReadOnlyList<IStepPhase> Phases => throw new System.NotImplementedException();
        public IReadOnlyList<ISubstepPhase> SubstepPhases => throw new System.NotImplementedException();

        /// <summary>A pipeline with `phase` run straight after the phase named `after`. Throws if there is none of that name, or one named as `phase` already.</summary>
        public StepPipeline InsertAfter(string after, IStepPhase phase) => throw new System.NotImplementedException();
        public StepPipeline InsertBefore(string before, IStepPhase phase) => throw new System.NotImplementedException();
        public StepPipeline InsertAfter(string after, ISubstepPhase phase) => throw new System.NotImplementedException();
        public StepPipeline InsertBefore(string before, ISubstepPhase phase) => throw new System.NotImplementedException();

        /// <summary>physics.js:5073 `step`: the crowd grid live around the phases (crowdgrid.js:80-92, its `finally` kept).</summary>
        public void Step(World world, double dt, IPhaseProbe probe = null) => throw new System.NotImplementedException();
    }

    /// <summary>The source's phases by name, in the source's order. The line is where stepWorld makes the call.</summary>
    public static class StepPhases
    {
        public const string Begin = "begin";                       // :5079-5081 stepStamp, measureNearestFoes, world.steps
        public const string Press = "press";                       // :5083 solvePress
        public const string Mire = "mire";                         // :5085 mireStep, if arena.works
        public const string Prelude = "prelude";                   // :5086-5118 per man: timers, intent, feet, stance
        public const string ChooseDetail = "chooseDetail";         // :5119
        public const string PhysicalMen = "physicalMen";           // :5120-5123 h, coarseStride, physicalMen
        public const string Substeps = "substeps";                 // :5124-5194, runs SubstepPhases WORLD.substeps times
        public const string Proxies = "proxies";                   // :5195-5207
        public const string HorseTimers = "horseTimers";           // :5208-5211
        public const string Aftermath = "aftermath";               // :5212-5224 per man: hand speed, seat or balance, knockOff, lostToSea
        public const string Props = "props";                       // :5225 moveProps
        public const string Debris = "debris";                     // :5226 moveDebris
        public const string Arrows = "arrows";                     // :5227 flyArrows
        public const string Nets = "nets";                         // :5228 flyNets
        public const string Thrown = "thrown";                     // :5229 flyThrown
        public const string Artillery = "artillery";               // :5230 stepArtillery
        public const string Ladders = "ladders";                   // :5231 stepLadders
        public const string Flame = "flame";                       // :5232 stepFlame
        public const string Brushes = "brushes";                   // :5233 holdBrushes
        public const string Lodged = "lodged";                     // :5235 carryStuck
        public const string Blocks = "blocks";                     // :5236 payForBlocks
        public const string End = "end";                           // :5237-5238 world.time, world.lastDt
    }

    /// <summary>The substep's phases by name, in the source's order (physics.js:5124-5194).</summary>
    public static class SubstepPhases
    {
        public const string Horses = "horses";                     // :5127-5130 stepHorse
        public const string Select = "select";                     // :5131-5140 moving, movingSpan
        public const string Integrate = "integrate";               // :5141-5147 relaxedTone, integrate, seatRider
        public const string Constraints = "constraints";           // :5148-5155 solveConstraints, solveJointLimits, updateWeapon x2
        public const string Clinches = "clinches";                 // :5156 holdClinch
        public const string Shoots = "shoots";                     // :5157 shootStep
        public const string Pins = "pins";                         // :5158 holdPin
        public const string Contacts = "contacts";                 // :5159 collideFighters
        public const string HorseContacts = "horseContacts";       // :5160-5163 strikeHorses, collideHorses
        public const string Whips = "whips";                       // :5164 stepWhips
        public const string Finish = "finish";                     // :5165-5187 halves, sleep, collideGround, velocities, limits, settle, seat
        public const string Impulses = "impulses";                 // :5188-5189 deliverImpulse, emptied
        public const string CrashQueue = "crashQueue";             // :5190-5193
    }

    /// <summary>A call into a module no slice has ported yet. Thrown, never skipped (CORE-SEAMS, C7.5).</summary>
    public sealed class NotPortedException : System.Exception
    {
        /// <param name="source">The source site, as `physics/flame.js stepFlame`.</param>
        public NotPortedException(string source) : base("not ported: " + source) { }
    }
}
