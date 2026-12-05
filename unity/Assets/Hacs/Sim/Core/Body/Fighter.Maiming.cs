// The members of Fighter and BodyModel that src/maiming.js reads and writes (slice C4a). Interface stubs: `vessels`, `maimShock`, `maimShockAt` are maiming.js's
// own (physics.js:207 declares them undefined); `bleed` and `adrenaline` are createFighter's (physics.js:200, :210), `bodyMassKg`, `massKg`, `skill` and
// `gear.courage` are buildBody's (body.js). They are declared here only so maiming.js compiles and is tested before E0's census and C6a generate the
// rest; when those land, delete the member from here (a duplicate is a compile error that says so).
using System.Collections.Generic;
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter
    {
        /// <summary>`fighter.vessels`: the great vessels opened; null (undefined) until the first (`vessels ??= []`).</summary>
        public List<Vessel> Vessels;

        /// <summary>`fighter.maimShock`, undefined until a limb is lost.</summary>
        public double? MaimShock;

        /// <summary>`fighter.maimShockAt`, the time it was set.</summary>
        public double? MaimShockAt;

        /// <summary>`fighter.bleed`: the share of his blood a second his wounds lose (physics.js:200); undefined at first.</summary>
        public double? Bleed;

        /// <summary>`fighter.adrenaline` (physics.js:210); undefined at first.</summary>
        public double? Adrenaline;
    }

    public sealed partial class BodyModel
    {
        /// <summary>`body.bodyMassKg`: the man, not his armour.</summary>
        public double? BodyMassKg;

        /// <summary>`body.massKg`.</summary>
        public double? MassKg;

        /// <summary>`body.skill`.</summary>
        public double? Skill;

        /// <summary>`body.gear`.</summary>
        public BodyGear Gear;
    }

    /// <summary>`body.gear` as maiming.js reads it: the kit's courage (more of it in body.js, C6a).</summary>
    public sealed class BodyGear
    {
        public double? Courage;
    }
}
