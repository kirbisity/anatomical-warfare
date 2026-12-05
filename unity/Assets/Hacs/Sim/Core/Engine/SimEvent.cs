// Interface stub (unity/ENGINE-DESIGN.md section 5). Source: `world.events.push({ time, kind, ... })`, 144 sites
// (physics.js 46, ai.js 17, ranged.js 11, grappling.js 10, mounted.js 8 ...; e.g. physics.js:5375 `fell`).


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
        // Fields: SimEvent.Fields.g.cs, generated from the census: the union of every kind's keys, each absent (null) where its kind does not set it.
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
