// What the player died of, told by what the simulation wrote down of it: the words `say.death.CAUSE` say it on the dark screen, so that he learns what to beware of.
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    public static class StoryDeath
    {
        /// <summary>How long before his end his clothes caught, or he struck the ground, for that to be what he died of (s): a man alight or broken by a fall lives on some while.</summary>
        private const double Alight = 45, Fell = 20;

        /// <summary>"cold", "river", "fire", "blade" or "fall"; null: none of them, or he lives.</summary>
        public static string Cause(World world)
        {
            Fighter me = world.Fighters[0];
            if (me.State != "out") return null;
            for (int i = world.Events.Count - 1; i >= 0; i--)
            {
                SimEvent e = world.Events[i];
                if (!Is(e, me)) continue;
                if (e.Kind == "drowned") return "river";
                if (e.Kind == "killed" && e.Effects != null && e.Effects.Contains("froze to death")) return "cold";
                if (e.Kind == "alight" && e.Time > world.Time - Alight) return "fire";
                if (e.Time < world.Time - Alight) break;
            }
            if (me.Burning != null) return "fire";
            if (me.LastWoundedBy.HasValue && me.LastWoundedBy.Value != me.Id) return "blade";
            for (int i = world.Events.Count - 1; i >= 0 && world.Events[i].Time > world.Time - Fell; i--)
                if (world.Events[i].Kind == "impact" && Is(world.Events[i], me)) return "fall";
            return null;
        }

        private static bool Is(SimEvent e, Fighter man) => e.Fighter is double id && id == man.Id;
    }
}
