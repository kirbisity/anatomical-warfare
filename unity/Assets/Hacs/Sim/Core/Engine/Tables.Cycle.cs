// The body cycle's tables on Tables (slice C6a; ENGINE-DESIGN 3.2): weapons.js, loadout.js, outfits.js, body.js, pose.js, built by Load in the
// chain's order (weapons -> loadout -> outfits -> body -> pose; joints.js has none). Each is its module's generated class (unity/Tools~/gen-<module>.mjs).
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>weapons.js: WEAPONS, SHIELDS, MATERIALS, BLADES, the guns' shots, GUN, ARROW ...</summary>
        public readonly WeaponsTables Weapons;

        /// <summary>loadout.js: CARRY, KIT_ARMS, KIT_FIRST, KIT_RIDE.</summary>
        public readonly LoadoutTables Loadout;

        /// <summary>outfits.js: OUTFITS, FACTIONS, HEADGEAR, HELMETS, the covers ...</summary>
        public readonly OutfitsTables Outfits;

        /// <summary>What each armour kind weighs and is made of, place by place (tables/armourbuild.json).</summary>
        public readonly ArmourBuildTables ArmourBuild;

        /// <summary>body.js: PARTICLES, SEGMENTS, BODY, FRAMES, PRESETS ...</summary>
        public readonly BodyTables Body;

        /// <summary>pose.js: POSE.</summary>
        public readonly PoseTables Pose;
    }
}
