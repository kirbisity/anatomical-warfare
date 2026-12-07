// audio/log.js's tables (slice AUD-a): ARMOUR_COVERING and HELM_COVERING, a game's (keyed by its kits' armour and its helms), and KIT_ARMOUR and
// MOVING_ARMOUR, generated (Tools~/gen-soundlog.mjs, Physics/SoundLogTables.g.cs). Made by a field initializer, so every constructor (Load,
// With) has them; nothing writes them. Slice S2 moves the game's ones to the pack (Tests/SurfaceArchitectureTests.cs keeps their baseline row).
namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>audio/log.js ARMOUR_COVERING, HELM_COVERING, KIT_ARMOUR, MOVING_ARMOUR (Physics/SoundLog.cs reads them).</summary>
        public readonly Physics.SoundLogTables SoundLog = new Physics.SoundLogTables();
    }
}
