// K-ERA: the era of a rider's kit, as data (the content pack's tables/horses.json (RIDER_ERA)): whether his horse is drawn with stirrups. Drawn only: the seat and the physics are the sim's own and do not read it. A kit's own entry
// is before its faction's; a kit with neither is as the page draws it (stirrups drawn, the viewer's say on the trapper).
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>tables/horses.json (RIDER_ERA): <c>{ "factions": { faction: { "stirrups": bool } }, "kits": { outfit kind: the same } }</c>.</summary>
    public sealed class RiderEra
    {
        /// <summary>The content pack's file.</summary>
        public const string File = "tables/horses.json";

        private readonly DataNode _factions;
        private readonly DataNode _kits;

        private RiderEra(DataNode root)
        {
            _factions = root["tables"]["RIDER_ERA"]["factions"];
            _kits = root["tables"]["RIDER_ERA"]["kits"];
        }

        /// <summary>No data: every rider as the page draws him.</summary>
        public static RiderEra None() => new RiderEra(Data.ParseJson("{\"tables\":{\"RIDER_ERA\":{\"factions\":{},\"kits\":{}}}}", "riderera"));

        /// <summary>A rider-era table written in JSON text (tests).</summary>
        public static RiderEra Of(string json) => new RiderEra(Data.ParseJson(json, "riderera"));

        /// <summary>The data of the game's content pack (DataFolder.Content()).</summary>
        public static RiderEra Load() => Load(DataFolder.Content());

        /// <summary>The data of <paramref name="content"/>'s tables/horses.json (RIDER_ERA).</summary>
        public static RiderEra Load(DataFolder content) => new RiderEra(content.Parse(File));

        /// <summary>The kit's entry, else its faction's, which holds <paramref name="key"/>; null if neither does.</summary>
        private DataNode Entry(string kind, string faction, string key)
        {
            if (kind != null && _kits.Has(kind) && _kits[kind].Has(key)) return _kits[kind][key];
            if (faction != null && _factions.Has(faction) && _factions[faction].Has(key)) return _factions[faction][key];
            return null;
        }

        /// <summary>1 stirrups drawn (the default), 0 left out.</summary>
        public int Stirrups(string kind, string faction)
        {
            DataNode node = Entry(kind, faction, "stirrups");
            return node != null && node.IsBool && !node.Bool() ? 0 : 1;
        }
    }
}
