// What the player died of, told by what the simulation wrote down of it: the words `say.death.CAUSE` say it on the dark screen, so that he learns what to beware of.
using Hacs.Sim.Engine;

namespace Hacs.Story
{
    public static class StoryDeath
    {
        /// <summary>How long before his end his clothes caught, or he struck the ground, for that to be what he died of (s): a man alight or broken by a fall lives on some while.</summary>
        private const double Alight = 45, Fell = 20;

        /// <summary>Who falls within this of a man's blow, throw or run into him died of the man, not of the ground (s).</summary>
        private const double Struck = 10;

        /// <summary>"cold", "river", "fire", "blade", "struck" (thrown or beaten down by a man, and no wound of his blade) or "fall"; null: none of them, or he lives.</summary>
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
            double end = world.Time;
            for (int i = world.Events.Count - 1; i >= 0; i--)
                if (Is(world.Events[i], me) && (world.Events[i].Kind == "killed" || world.Events[i].Kind == "knockout")) { end = world.Events[i].Time; break; }
            for (int i = world.Events.Count - 1; i >= 0 && world.Events[i].Time > end - Struck; i--)
                if (ByAMan(world.Events[i], me)) return "struck";
            for (int i = world.Events.Count - 1; i >= 0 && world.Events[i].Time > world.Time - Fell; i--)
                if (world.Events[i].Kind == "impact" && Is(world.Events[i], me)) return "fall";
            return null;
        }

        private static bool ByAMan(SimEvent e, Fighter man) =>
            (e.Kind == "landed" || e.Kind == "throw" || e.Kind == "takedown" || e.Kind == "crash") && e.Defender is double him && him == man.Id && e.Attacker is double by && by >= 0 && by != man.Id;

        private static bool Is(SimEvent e, Fighter man) => e.Fighter is double id && id == man.Id;
    }
}
