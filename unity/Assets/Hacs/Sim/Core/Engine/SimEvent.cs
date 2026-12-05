// Interface stub (unity/ENGINE-DESIGN.md section 5). Source: `world.events.push({ time, kind, ... })`, 144 sites
// (physics.js 46, ai.js 17, ranged.js 11, grappling.js 10, mounted.js 8 ...; e.g. physics.js:5375 `fell`).
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>
    /// One event. The source's events are one duck-typed record read by field, whatever the kind (tools/oracle.js:167-173 reads
    /// `kind`, `attacker`, `punch`, `speed`, `fighter`, `other`, `energy` off any of them), so this is one class with the union
    /// of the fields, each absent (null) unless its kind sets it. Partial: a mechanism adds its fields in its own file.
    /// The field set is closed by the field census (design 5.1), not by hand.
    /// </summary>
    public sealed partial class SimEvent
    {
        public double Time;
        public string Kind;
        public int? Fighter;
        public int? Attacker;
        public int? Defender;
        public int? Other;
        public string Punch;
        public double? Speed;
        public double? Energy;
        public bool? OnOneFoot;
        /// <summary>English effect text: data, read by regexp (tools/oracle.js:67-74). Exact strings are part of the contract.</summary>
        public List<string> Effects;
        // (Points an event holds are `double[]` shared by reference with the man's own record, `fighter.blowAt`:
        // src/simsnapshot.js:5-6. Their fields come with the census.)
    }

    /// <summary>The kinds the oracle reads (tools/oracle.js:77-101, :167-173). The rest come with the slices that raise them.</summary>
    public static class EventKinds
    {
        public const string Landed = "landed";
        public const string Disarmed = "disarmed";
        public const string Deflect = "deflect";
        public const string HalfSword = "halfSword";
        public const string Severed = "severed";
        public const string WeaponBroke = "weaponBroke";
        public const string Killed = "killed";
        public const string Knockout = "knockout";
        public const string BledOut = "bledOut";
        public const string Clash = "clash";
        public const string Fell = "fell";
    }
}
