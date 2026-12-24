// What a hand works against, beside where it is wanted: the pose's own reading of the force through an arm (Body/Pose.cs). Not a key of the source's
// intent and not in a snapshot: an intent is made anew each time a man thinks, so it never outlives the act that set it.
namespace Hacs.Sim.Engine
{
    public sealed partial class Intent
    {
        /// <summary>
        /// The point (his own frame, as his hands' targets) a hand pulls from or pushes at: a bow's grip for the string hand. The forearm then lies on
        /// the line from it through the hand, the elbow beyond the hand, as an arm that draws or thrusts holds it. Null: the arm's usual elbow.
        /// </summary>
        [NotInSnapshot] public double[] LAgainst, RAgainst;
    }
}
