// A man under an order with an enemy on him before he is at his place (Unity's own: the page sends him on, his hands down: he neither struck nor guarded till he was within the order's leash, 1.5 m,
// of his place). His feet are the order's, his hands his own: his think fights (Decide), then KeepWay gives his feet back to the order. The one who bars his way he fights where he stands.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>How much further than a weapon reaches an enemy is on him (m): half a step.</summary>
        private const double OnHimWithin = 0.3;

        /// <summary>
        /// Whether his think is to fight on the way to `place`: an enemy on his feet within the reach of the one's weapon or the other's, his own man or one who strikes at him. His feet go on to the
        /// place (fighter.WayTo), but where that enemy bars the way, or comes on horseback. A shooter with his shot in hand goes on, unless his way is barred: in a fight he would let his bow fall.
        /// </summary>
        private static bool SetUponOnTheWay(AiData d, World world, Fighter fighter, Fighter opponent, double[] place)
        {
            Fighter on = OnHim(fighter, opponent) ? opponent : null;
            for (int i = 0; i < world.Fighters.Count && on == null; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Punch != null && other.Punch.Target == fighter.Id && IntentFns.Hostile(other, fighter) && OnHim(fighter, other)) on = other;
            }
            if (on == null) return false;
            bool barred = on.Mount != null || BarsWay(world, fighter, on, place);
            if (!barred && AiFns.ShootsAt(world.Tables, fighter)) return false;
            if (!barred) fighter.WayTo = place;
            return true;
        }

        private static bool OnHim(Fighter fighter, Fighter other) =>
            other.State == "up" && other.Crawling != true && CommandApart(CommandAt(fighter), CommandAt(other)) < Js.Max(Wounding.ReachOf(fighter), Wounding.ReachOf(other)) + other.Body.Lengths.HeadRadius + OnHimWithin;

        /// <summary>Whether a man stands in the way to a place: before him on the straight line, nearer than the two of them can pass (WORLD.press `body`, each).</summary>
        private static bool BarsWay(World world, Fighter fighter, Fighter other, double[] place)
        {
            double[] me = CommandAt(fighter), him = CommandAt(other);
            double wayX = place[0] - me[0], wayZ = place[1] - me[1], far = JsMath.Hypot(wayX, wayZ);
            if (far < 1e-6) return false;
            double along = ((him[0] - me[0]) * wayX + (him[1] - me[1]) * wayZ) / far, across = ((him[0] - me[0]) * -wayZ + (him[1] - me[1]) * wayX) / far;
            return along > 0 && along < far && System.Math.Abs(across) < 2 * world.Tables.Config.World.Press.Body;
        }

        /// <summary>After such a think: his feet to `place`, his face to his man. Not in a grip, a finish, a charge or a step out of a blow's way: that is done first.</summary>
        internal static void KeepWay(AiData d, World world, Fighter fighter, double[] place)
        {
            if (fighter.State != "up" || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null || fighter.Finisher != null || fighter.Rush != null || !fighter.LowStrike.IsNullish) return;
            if (fighter.Defence?.Name == "stepBack" || fighter.Defence?.Name == "sidestep" || fighter.Defence?.Name == "evade") return;
            Fighter man = fighter.Focus == null ? null : JsObj.At(world.Fighters, fighter.Focus.Value);
            if (man == null) return;
            fighter.Running = false;
            fighter.JsSet("running");
            StepTo(d, fighter, place, man);
        }
    }
}
