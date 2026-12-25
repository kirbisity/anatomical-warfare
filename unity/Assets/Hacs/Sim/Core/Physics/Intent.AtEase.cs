// How a man who waits stands is his own (Unity's own; the motion lane). The stance of a man at ease (IntentFns.EaseRest) was one stance for every man: a rank of men waiting was a rank of
// the same man. Here it is his: how wide and how split his feet are, which foot is ahead, how he stoops, and the leg he rests his weight on, changed now and then. From what he is (his
// build, his age, what he carries, how drilled he is, his breath) and from his own numbers (Fighter.Life, drawn once when he is made: the idle's phases), so it costs a few sines a man and
// is the same in every run of a seed. All of it by the share he is at ease: on his guard he stands as his style has him.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        /// <summary>
        /// Standing feet, of the walk's stance: the narrowest and the widest a man keeps them; and how much wider a man stands for carrying his own weight again in gear. How far one foot
        /// is ahead, of <see cref="RestStagger"/>: from the other foot a little ahead to this foot well ahead.
        /// </summary>
        private const double EaseNarrow = 0.85, EaseWide = 1.4, EaseWidePerLoad = 0.6, EaseSplitLeast = -0.7, EaseSplitMost = 1.7;

        /// <summary>
        /// The stoop of a man at ease (rad): for each year past thirty, for carrying his own weight again, and for having no breath left. And how far his knees give under that load, of his height.
        /// </summary>
        private const double StoopFromAge = 30, StoopPerYear = 0.0018, StoopPerLoad = 0.16, StoopWinded = 0.14, KneesPerLoad = 0.02;

        /// <summary>
        /// The leg he rests on: how long he keeps to one (s, the least and the most; a drilled man longer), how far over that foot his hips go (of the way to it, the least and the most a man
        /// does), how far the other hip drops (rad, at the most), and how far a man stands turned from the square (rad, either way).
        /// </summary>
        private const double RestLegLeast = 14, RestLegMost = 50, RestLegDrilled = 1.6, RestLegOverLeast = 0.15, RestLegOverMost = 0.85, RestHipDrop = 0.075, EaseTurned = 0.14;

        /// <summary>One of his own numbers, 0 to 1: the idle's phase of that index (Fighter.Life, drawn when he was made).</summary>
        private static double Own(Fighter fighter, int index)
        {
            double[] phases = fighter.Life?.Phases;
            return phases == null || phases.Length == 0 ? 0.5 : phases[index % phases.Length] / (System.Math.PI * 2);
        }

        /// <summary>What he carries, of his own weight (0 for a man in his shirt; about a third in 25 kg of plate).</summary>
        private static double LoadShare(Fighter fighter)
        {
            double gear = fighter.Body.GearKg ?? 0, own = fighter.Body.BodyMassKg ?? 0;
            return own > 0 && gear > 0 ? Js.Min(1, gear / own) : 0;
        }

        /// <summary>The stance of this man at ease: a walk's, stood still, as wide and as split as he keeps it, stooped as his years, his load and his breath stoop him.</summary>
        private static Stance RestStance(PoseRoom room, CfgWorld w, Fighter fighter)
        {
            Stance rest = room.Copy(w.Walk.Stance);
            double load = LoadShare(fighter);
            if (TEMP_OldStand) { rest.Stagger = RestStagger; rest.JsSet("stagger"); return rest; }
            rest.Width = rest.Width * (EaseNarrow + (EaseWide - EaseNarrow) * Own(fighter, 6)) * (1 + EaseWidePerLoad * load);
            rest.Stagger = RestStagger * (EaseSplitLeast + (EaseSplitMost - EaseSplitLeast) * Own(fighter, 5));
            rest.JsSet("stagger");
            double age = fighter.Body.Inputs?.Age ?? StoopFromAge;
            rest.Lean = rest.Lean + Js.Max(0, age - StoopFromAge) * StoopPerYear + StoopPerLoad * load + StoopWinded * Js.Max(0, Js.Min(1, 1 - fighter.Stamina));
            rest.Crouch = rest.Crouch + KneesPerLoad * load;
            return rest;
        }

        /// <summary>
        /// The leg he rests on, by the share he is at ease: his hips over that foot and the other hip dropped, changed for the other leg now and then (the change itself takes a breath or
        /// two), and his trunk turned a little from the square, each man his own way. Laid over the intent's sway, hip roll and twist; his feet stay where they are.
        /// </summary>
        private static void RestOnALeg(World world, Fighter fighter, Intent intent, double share)
        {
            double H = N(fighter.Body.HeightM), training = fighter.Body.Inputs?.Training ?? 0.5;
            double keeps = (RestLegLeast + (RestLegMost - RestLegLeast) * Own(fighter, 7)) * (1 + (RestLegDrilled - 1) * training);
            double wave = JsMath.Sin(world.Time * System.Math.PI * 2 / keeps + (fighter.Life?.Phases != null && fighter.Life.Phases.Length > 8 ? fighter.Life.Phases[8] : 0));
            // (On one leg most of the time, the change a tenth of the period.)
            double side = Js.Max(-1, Js.Min(1, wave * 3.2));
            side = side * (1.5 - 0.5 * side * side);
            double over = (RestLegOverLeast + (RestLegOverMost - RestLegOverLeast) * Own(fighter, 9)) * side * share;
            // (Half the way between his feet across, as the pose stands them: the stance's width of the lead and rear feet's sides.)
            PoseTable pose = world.Tables.Pose.Pose;
            double half = System.Math.Abs(pose.LeadFoot[1] - pose.RearFoot[1]) / 2 * H * (intent.Stance?.Width ?? 1);
            intent.Sway = (intent.Sway ?? 0) + over * half;
            Key(intent, "sway");
            intent.HipRoll = (intent.HipRoll ?? 0) + over * RestHipDrop;
            Key(intent, "hipRoll");
            intent.Twist = (intent.Twist ?? 0) + (Own(fighter, 10) * 2 - 1) * EaseTurned * share;
        }
    }
}
