// A man under an order with an enemy on him before he is at his place (Unity's own: the page sends him on, his hands down: he neither struck nor guarded till he was within the order's leash, 1.5 m,
// of his place). His feet are the order's, his hands his own: his think fights (Decide), then KeepWay gives his feet back to the order. The one who bars his way he fights where he stands.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>How much further than his weapon's reach a man's blow carries (m): half a step in with it.</summary>
        private const double StepIn = 0.3;

        /// <summary>
        /// Whether he has come to his place under this order and is still at it: within `arrive` m of it once, and no further than the order's leash from it since. A shape's place, or a line's he joins
        /// from afar, he has to come to first; his own ground, or his place in a march, he is at from the start.
        /// </summary>
        private static bool HasCome(Fighter fighter, OrderGiven command, double away, double leash, double arrive)
        {
            if (away >= leash) fighter.CameUnder = double.NaN;
            else if (away <= arrive) fighter.CameUnder = command.Serial;
            return fighter.CameUnder == command.Serial;
        }

        /// <summary>
        /// Whether his think is to fight on the way to `place`: his own man within reach of his weapon, or one who fights him or strikes at him with him in his. His feet go on to the
        /// place (fighter.WayTo), but where that enemy bars the way, or comes on horseback. A shooter with his shot in hand goes on, unless his way is barred: in a fight he would let his bow fall.
        /// </summary>
        private static bool SetUponOnTheWay(AiData d, World world, Fighter fighter, Fighter opponent, double[] place)
        {
            // (A rider's feet are his horse's: riding.js has him, no order's place on foot.)
            if (fighter.Mount != null) return false;
            Fighter on = opponent;
            // (His own man within his weapon's reach; or one who fights him and has him in his. One who only stands there with a long weapon does not hold him up.)
            if (!Reaches(fighter, opponent) && !(opponent.Focus == fighter.Id && Reaches(opponent, fighter, StepIn)))
            {
                on = StrikerAt(world, fighter);
                if (on == null || !Reaches(on, fighter, StepIn)) return false;
            }
            bool barred = on.Mount != null || BarsWay(world, fighter, on, place);
            if (!barred && AiFns.ShootsAt(world.Tables, fighter)) return false;
            if (!barred) fighter.WayTo = place;
            return true;
        }

        /// <summary>Whether a man's weapon reaches another on his feet from where he stands.</summary>
        private static bool Reaches(Fighter fighter, Fighter other, double more = 0)
        {
            if (fighter.State != "up" || other.State != "up" || other.Crawling == true) return false;
            double within = Wounding.ReachOf(fighter) + other.Body.Lengths.HeadRadius + more;
            return ApartSquared(fighter, other) < within * within;
        }

        private static double ApartSquared(Fighter one, Fighter other)
        {
            double x = other.X[P.Pelvis * 3] - one.X[P.Pelvis * 3], z = other.X[P.Pelvis * 3 + 2] - one.X[P.Pelvis * 3 + 2];
            return x * x + z * z;
        }

        /// <summary>
        /// The nearest enemy with a blow under way at him, or null: he who strikes tells whom he strikes, all of them looked over once a step for everybody. (One who began his blow this very step is
        /// seen at the next.)
        /// </summary>
        private static Fighter StrikerAt(World world, Fighter fighter)
        {
            AiScratch scratch = world.Engine.Ai.Scratch;
            int men = world.Fighters.Count;
            if (scratch.StrikersAt != world.Time || scratch.Strikers == null || scratch.Strikers.Length < men)
            {
                if (scratch.Strikers == null || scratch.Strikers.Length < men) scratch.Strikers = new Fighter[men];
                else System.Array.Clear(scratch.Strikers, 0, scratch.Strikers.Length);
                scratch.StrikersAt = world.Time;
                for (int i = 0; i < men; i++)
                {
                    Fighter other = world.Fighters[i];
                    double? at = other.Punch?.Target;
                    if (at == null || !(at.Value >= 0) || at.Value >= men) continue;
                    Fighter struck = world.Fighters[(int)at.Value], before = scratch.Strikers[(int)at.Value];
                    if (IntentFns.Hostile(other, struck) && (before == null || ApartSquared(struck, other) < ApartSquared(struck, before))) scratch.Strikers[(int)at.Value] = other;
                }
            }
            int id = (int)fighter.Id;
            return id >= 0 && id < men ? scratch.Strikers[id] : null;
        }

        /// <summary>Whether a man stands in the way to a place: before him on the straight line, nearer than the two of them can pass (WORLD.press `body`, each).</summary>
        private static bool BarsWay(World world, Fighter fighter, Fighter other, double[] place)
        {
            double meX = fighter.X[P.Pelvis * 3], meZ = fighter.X[P.Pelvis * 3 + 2];
            double wayX = place[0] - meX, wayZ = place[1] - meZ, far = JsMath.Hypot(wayX, wayZ);
            if (far < 1e-6) return false;
            double toX = other.X[P.Pelvis * 3] - meX, toZ = other.X[P.Pelvis * 3 + 2] - meZ;
            double along = (toX * wayX + toZ * wayZ) / far, across = (toZ * wayX - toX * wayZ) / far;
            return along > 0 && along < far && System.Math.Abs(across) < 2 * world.Tables.Config.World.Press.Body;
        }

        /// <summary>After such a think: his feet to `place`, his face to his man. Not in a grip, a finish, a charge or a step out of a blow's way: that is done first.</summary>
        internal static void KeepWay(AiData d, World world, Fighter fighter, double[] place)
        {
            if (fighter.State != "up" || fighter.Mount != null || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null || fighter.Finisher != null || fighter.Rush != null || !fighter.LowStrike.IsNullish) return;
            if (fighter.Defence?.Name == "stepBack" || fighter.Defence?.Name == "sidestep" || fighter.Defence?.Name == "evade") return;
            Fighter man = fighter.Focus == null ? null : JsObj.At(world.Fighters, fighter.Focus.Value);
            if (man == null) return;
            fighter.Running = false;
            fighter.JsSet("running");
            StepTo(d, fighter, place, man);
        }
    }
}
