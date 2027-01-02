// The step, in the source's order, as one table that reads top to bottom (unity/ENGINE-DESIGN.md section 2).
// Source: src/physics.js step :5073, stepWorld :5078-5239. The order is code here, not data and not world state.
// The two `Run` switches and the two loops are the design itself and are written out; each phase's body is its slice's port, and the
// frame's own lines are here: the step's crowd grid (:5075), the substep loop (:5124-5125), the crash queue (:5190-5193), the end (:5237-5238).

namespace Hacs.Sim.Engine
{
    /// <summary>
    /// stepWorld's world-level calls and loops, in the source's order: the enum's order is the step's order.
    /// A name (first letter small) is the phase's key in the JS probes. The line is where stepWorld makes the call.
    /// </summary>
    public enum StepPhase
    {
        Begin,          // :5079-5081 stepStamp, measureNearestFoes, world.steps
        Press,          // :5083 solvePress
        Mire,           // :5085 mireStep, if arena.works
        Prelude,        // :5086-5118 per man: timers, intent, feet, stance
        ChooseDetail,   // :5119
        PhysicalMen,    // :5120-5123 h, coarseStride, physicalMen
        Substeps,       // :5124-5194 the SubstepPhases, WORLD.substeps times
        Proxies,        // :5195-5207
        HorseTimers,    // :5208-5211
        Aftermath,      // :5212-5224 per man: hand speed, seat or balance, knockOff, lostToSea
        Props,          // :5225 moveProps
        Debris,         // :5226 moveDebris
        Arrows,         // :5227 flyArrows
        Nets,           // :5228 flyNets
        Thrown,         // :5229 flyThrown
        Artillery,      // :5230 stepArtillery
        Ladders,        // :5231 stepLadders
        Flame,          // :5232 stepFlame
        Brushes,        // :5233 holdBrushes
        Lodged,         // :5235 carryStuck
        Blocks,         // :5236 payForBlocks
        End,            // :5237-5238 world.time, world.lastDt
    }

    /// <summary>The substep loop's calls and loops, in the source's order (physics.js:5124-5194).</summary>
    public enum SubstepPhase
    {
        Horses,         // :5127-5130 stepHorse
        Select,         // :5131-5140 moving, movingSpan
        Integrate,      // :5141-5147 relaxedTone, integrate, seatRider
        Constraints,    // :5148-5155 solveConstraints, solveJointLimits, updateWeapon x2
        Clinches,       // :5156 holdClinch
        Shoots,         // :5157 shootStep
        Pins,           // :5158 holdPin
        Contacts,       // :5159 collideFighters
        HorseContacts,  // :5160-5163 strikeHorses, collideHorses
        Whips,          // :5164 stepWhips
        Finish,         // :5165-5187 halves, sleep, collideGround, velocities, limits, settle, seat
        Impulses,       // :5188-5189 deliverImpulse; then a new empty list
        CrashQueue,     // :5190-5193 crashDv = null; the queue cleared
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
        void Before(World world, StepPhase phase);
        void After(World world, StepPhase phase);
        void Before(World world, SubstepPhase phase, in Substep substep);
        void After(World world, SubstepPhase phase, in Substep substep);
    }

    public static class Stepping
    {
        public const int StepPhaseCount = (int)StepPhase.End + 1;
        public const int SubstepPhaseCount = (int)SubstepPhase.CrashQueue + 1;

        /// <summary>
        /// physics.js:5073 `step`: `withCrowdGrid('step', world, () =&gt; stepWorld(world, dt))`, the step's crowd grid filled and live around the
        /// phases, and let go in a `finally` (crowdgrid.js:80-92). Only here is the grid filled: a phase run alone has it as the probe dumped it.
        /// The probe's calls are inside it, as the JS probe's boundaries are inside the source's.
        /// </summary>
        public static void Step(World world, double dt, IPhaseProbe probe = null) => Hacs.Sim.Physics.CrowdGridFns.WithCrowdGrid("step", world, () => StepWorld(world, dt, probe));

        /// <summary>physics.js:5078 `stepWorld`: every phase once, in the enum's order.</summary>
        public static void StepWorld(World world, double dt, IPhaseProbe probe = null)
        {
            for (int at = 0; at < StepPhaseCount; at += 1)
            {
                StepPhase phase = (StepPhase)at;
                if (probe != null) probe.Before(world, phase);
                Run(world, phase, dt, probe);
                if (probe != null) probe.After(world, phase);
            }
        }

        /// <summary>One phase, alone (a parity run) or in its turn. The table: read it top to bottom beside stepWorld.</summary>
        public static void Run(World world, StepPhase phase, double dt, IPhaseProbe probe = null)
        {
            switch (phase)
            {
                case StepPhase.Begin: Begin(world); return;
                case StepPhase.Press: Press(world, dt); return;
                case StepPhase.Mire: Mire(world, dt); return;
                case StepPhase.Prelude: Prelude(world, dt); return;
                case StepPhase.ChooseDetail: ChooseDetail(world); return;
                case StepPhase.PhysicalMen: PhysicalMen(world, dt); return;
                case StepPhase.Substeps: Substeps(world, dt, probe); return;
                case StepPhase.Proxies: Proxies(world, dt); return;
                case StepPhase.HorseTimers: HorseTimers(world, dt); return;
                case StepPhase.Aftermath: Aftermath(world); return;
                case StepPhase.Props: Props(world, dt); return;
                case StepPhase.Debris: Debris(world, dt); return;
                case StepPhase.Arrows: Arrows(world, dt); return;
                case StepPhase.Nets: Nets(world, dt); return;
                case StepPhase.Thrown: Thrown(world, dt); return;
                case StepPhase.Artillery: Artillery(world, dt); return;
                case StepPhase.Ladders: Ladders(world, dt); return;
                case StepPhase.Flame: Flame(world, dt); return;
                case StepPhase.Brushes: Brushes(world, dt); return;
                case StepPhase.Lodged: Lodged(world); return;
                case StepPhase.Blocks: Blocks(world); return;
                case StepPhase.End: End(world, dt); return;
                default: throw new System.ArgumentOutOfRangeException(nameof(phase));
            }
        }

        /// <summary>One substep (physics.js:5125-5193): every substep phase once, in the enum's order.</summary>
        public static void RunSubstep(World world, in Substep substep, IPhaseProbe probe = null)
        {
            for (int at = 0; at < SubstepPhaseCount; at += 1)
            {
                SubstepPhase phase = (SubstepPhase)at;
                if (probe != null) probe.Before(world, phase, substep);
                Run(world, phase, substep);
                if (probe != null) probe.After(world, phase, substep);
            }
        }

        /// <summary>One substep phase, alone or in its turn.</summary>
        public static void Run(World world, SubstepPhase phase, in Substep substep)
        {
            switch (phase)
            {
                case SubstepPhase.Horses: Horses(world, substep); return;
                case SubstepPhase.Select: Select(world, substep); return;
                case SubstepPhase.Integrate: Integrate(world, substep); return;
                case SubstepPhase.Constraints: Constraints(world, substep); return;
                case SubstepPhase.Clinches: Clinches(world); return;
                case SubstepPhase.Shoots: Shoots(world); return;
                case SubstepPhase.Pins: Pins(world, substep); return;
                case SubstepPhase.Contacts: Contacts(world, substep); return;
                case SubstepPhase.HorseContacts: HorseContacts(world, substep); return;
                case SubstepPhase.Whips: Whips(world, substep); return;
                case SubstepPhase.Finish: Finish(world, substep); return;
                case SubstepPhase.Impulses: Impulses(world); return;
                case SubstepPhase.CrashQueue: CrashQueue(world); return;
                default: throw new System.ArgumentOutOfRangeException(nameof(phase));
            }
        }

        // ---- the phases: each is the source's lines, whole, ported by the slice named in design section 6 ----
        static void Begin(World world) => Physics.Timers.Begin(world);                                 // :5079-5081
        static void Press(World world, double dt) => Physics.Press.Step(world, dt);                    // :5083
        static void Mire(World world, double dt) { if (world.Arena.Works != null) Physics.FieldWorks.MireStep(world, dt); } // :5085
        static void Prelude(World world, double dt) => Physics.Roots.Prelude(world, dt);               // :5086-5118
        static void ChooseDetail(World world) => Physics.IntentFns.ChooseDetail(world);               // :5119
        static void PhysicalMen(World world, double dt) => Physics.IntentFns.PhysicalMenPhase(world, dt); // :5120-5123
        /// <summary>
        /// :5124-5125 `for (let substep = 0; substep &lt; WORLD.substeps; substep += 1) { const time = world.time + substep * h; ... }`: each
        /// substep's phases (RunSubstep). `h` is stepWorld's local (:5120, `dt / WORLD.substeps`), kept by PhysicalMen in Engine.Physics.H so the
        /// loop runs alone from a probe's world; unset (no PhysicalMen ran on this world) there is no h, and that is thrown, never guessed.
        /// The kept h must be this phase's own `dt / WORLD.substeps` to the bit: an h left by another step, or the loop run alone with another
        /// dt, is thrown too (REVIEW-5 F2), never used.
        /// </summary>
        static void Substeps(World world, double dt, IPhaseProbe probe)
        {
            double h = world.Engine.Physics.H ?? throw new System.InvalidOperationException("stepWorld's h (physics.js:5120) unset before the substeps: PhysicalMen has not run on this world");
            double substeps = world.Tables.Config.World.Substeps;
            if (System.BitConverter.DoubleToInt64Bits(h) != System.BitConverter.DoubleToInt64Bits(dt / substeps))
                throw new System.InvalidOperationException("stepWorld's h (physics.js:5120) is not this step's dt / WORLD.substeps: kept " + Foundation.Js.NumberToString(h) + ", dt " + Foundation.Js.NumberToString(dt) + " (a stale h, or the substeps run alone with another dt)");
            for (int substep = 0; substep < substeps; substep += 1)
            {
                double time = world.Time + substep * h;
                RunSubstep(world, new Substep(substep, h, time), probe);
            }
        }
        static void Proxies(World world, double dt) => Physics.IntentFns.Proxies(world, dt);           // :5195-5207
        static void HorseTimers(World world, double dt) => Hacs.Sim.Physics.Mounted.HorseTimersPhase(world, dt); // :5208-5211
        static void Aftermath(World world) => Physics.Balance.Aftermath(world);                         // :5212-5224
        static void Props(World world, double dt) => Physics.Props.MoveProps(world, dt);               // :5225
        static void Debris(World world, double dt) => Physics.Wounding.MoveDebris(world, dt);          // :5226
        static void Arrows(World world, double dt) { if (world.Arrows.Count > 0) Physics.Ranged.FlyArrows(world, dt); }      // :5227
        static void Nets(World world, double dt) { if (world.Nets?.Count > 0) Physics.NetFns.FlyNets(world, dt); }        // :5228
        static void Thrown(World world, double dt) { if (world.Thrown?.Count > 0) Physics.ThrowableFns.FlyThrown(world, dt); }      // :5229
        static void Artillery(World world, double dt) => Hacs.Sim.Physics.Artillery.Phase(world, dt);   // :5230
        static void Ladders(World world, double dt) { if (world.SiegeLadders != null) Physics.Ladders.StepLadders(world, dt); } // :5231
        static void Flame(World world, double dt) => Hacs.Sim.Physics.Flame.Phase(world, dt);           // :5232
        static void Brushes(World world, double dt) { if (Physics.Brush.BrushTouchesOf(world) != null) Physics.Brush.HoldBrushes(world, dt); } // :5233
        static void Lodged(World world) { if (world.Lodging == true && world.Debris.Count > 0) Physics.Lodge.CarryStuck(world); } // :5235
        static void Blocks(World world) => Physics.IntentFns.PayForBlocks(world);                     // :5236
        static void End(World world, double dt)                                                        // :5237-5238
        {
            world.Time += dt;
            world.LastDt = dt;
            Hacs.Sim.Physics.HandsDrawn.Step(world, dt);   // (Unity's own: what is drawn, read by nothing in the fight)
        }

        static void Horses(World world, in Substep s) => Hacs.Sim.Physics.Mounted.HorsesPhase(world, s.Index, s.H, world.Engine.Physics.Stride.Value); // :5127-5130
        static void Select(World world, in Substep s) => Hacs.Sim.Physics.SolverPhases.Select(world, s);              // :5131-5140
        static void Integrate(World world, in Substep s) => Hacs.Sim.Physics.SolverPhases.Integrate(world, s);        // :5141-5147
        static void Constraints(World world, in Substep s) => Hacs.Sim.Physics.SolverPhases.Constraints(world, s);    // :5148-5155
        static void Clinches(World world)                                                                    // :5156
        {
            System.Collections.Generic.List<Fighter> bodies = world.Engine.Physics.Bodies;
            for (int at = 0; at < bodies.Count; at += 1)
                if (bodies[at].Clinch?.Neck != null) Hacs.Sim.Physics.NeckHold.Hold(world, bodies[at]);
                else if (bodies[at].Clinch != null) Hacs.Sim.Physics.Grappling.HoldClinch(world, bodies[at]);
        }
        static void Shoots(World world)                                                                      // :5157
        {
            // (`rush?.shoot !== undefined` as `!= null`: a null shoot would pass the source's test and fail this one, but none is held. The census
            // saw `rush.shoot` absent or a number, never null (Rush.Shoot is [Js(Optional = true)], no Undefined: startRush, physics.js:3283, writes
            // `target.id`), so a C# null is only the source's undefined. A census that sees one null makes this a tripwire's business: A6.)
            System.Collections.Generic.List<Fighter> bodies = world.Engine.Physics.Bodies;
            for (int at = 0; at < bodies.Count; at += 1) if (bodies[at].Rush != null && Hacs.Sim.Physics.Grappling.RushShoot(bodies[at].Rush) != null) Hacs.Sim.Physics.Grappling.ShootStep(world, bodies[at]);
        }
        static void Pins(World world, in Substep s)                                                          // :5158
        {
            System.Collections.Generic.List<Fighter> bodies = world.Engine.Physics.Bodies;
            for (int at = 0; at < bodies.Count; at += 1) if (bodies[at].Pin != null) Hacs.Sim.Physics.Grappling.HoldPin(world, bodies[at], s.H);
        }
        static void Contacts(World world, in Substep s) => Physics.Contacts.CollideFighters(world, s.H, s.Time, s.Index); // :5159
        static void HorseContacts(World world, in Substep s) => Hacs.Sim.Physics.Mounted.HorseContactsPhase(world, s.Time, s.H); // :5160-5163
        static void Whips(World world, in Substep s) => Physics.Whip.StepWhips(world, s.H);         // :5164
        static void Finish(World world, in Substep s) => Hacs.Sim.Physics.SolverPhases.Finish(world, s);              // :5165-5187
        /// <summary>:5188-5189. An index loop re-reading Count; then `world.PendingImpulses = new List` (a new list, not a Clear).</summary>
        static void Impulses(World world) => Hacs.Sim.Physics.SolverPhases.Impulses(world);
        /// <summary>
        /// :5190-5193 `if (world.crashQueued) { for (const fighter of world.crashQueued) fighter.crashDv = null; world.crashQueued.length = 0; }`:
        /// `length = 0` is a Clear of the same list (the world keeps it), not a new one.
        /// </summary>
        static void CrashQueue(World world)
        {
            System.Collections.Generic.List<Fighter> queued = world.CrashQueued;
            if (queued == null) return;
            for (int at = 0; at < queued.Count; at += 1) // js-for-of
            {
                queued[at].CrashDv = null;
                queued[at].JsSet("crashDv");
            }
            queued.Clear();
        }
    }

    /// <summary>A call into a module no slice has ported yet. Thrown, never skipped (CORE-SEAMS, C7.5).</summary>
    public sealed class NotPortedException : System.Exception
    {
        /// <param name="source">The source site, as `physics/flame.js stepFlame`.</param>
        public NotPortedException(string source) : base("not ported: " + source) { }
    }
}
